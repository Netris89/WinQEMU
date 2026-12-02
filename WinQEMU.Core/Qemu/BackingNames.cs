using WinQEMU.Core.Models;

namespace WinQEMU.Core.Qemu
{
    /// <summary>
    /// The base an overlay names in its header, made to match the chain the descriptor records. QEMU writes the base of a
    /// live snapshot's overlay as an absolute path (blockdev-snapshot-sync), and qemu-img and QEMU follow that header,
    /// not the descriptor. A library copied elsewhere and kept at the old place then read the original's images: a copy
    /// that changed when the original merged a snapshot, and an original that a write through the copy could never reach
    /// but whose deletion broke the copy. A library moved to another drive did not start at all (base not found).
    /// </summary>
    /// <remarks>
    /// The descriptor is the authority here, as everywhere for the chains ("recorded, not rediscovered"): each overlay is
    /// rebased, header only (<c>rebase -u</c>), on the image the descriptor puts under it, named relatively when it lies in
    /// the machine's folder (the chain then survives moving or copying the folder, as linked clones already do), absolutely
    /// otherwise (an image attached from elsewhere stays where it is when the library moves). Nothing is rewritten when the
    /// header already says that, so a start after the first costs one qemu-img info per overlay. An image a running QEMU
    /// holds (a linked clone reading a retained level) refuses to be rewritten: left as it is, and said.
    /// </remarks>
    public static class BackingNames
    {
        /// <summary>The name <paramref name="overlayPath"/> should give its base <paramref name="basePath"/>.</summary>
        public static string For(VmConfig config, string overlayPath, string basePath)
        {
            var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(config.FolderPath)) + Path.DirectorySeparatorChar;
            var fullBase = Path.GetFullPath(basePath);
            return fullBase.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
                ? Path.GetRelativePath(Path.GetDirectoryName(Path.GetFullPath(overlayPath))!, fullBase)
                // qemu-system opens the names it reads by the ANSI API: an accented absolute path is given by its short name.
                : QemuArgumentBuilder.QemuReadablePath(fullBase);
        }

        /// <summary>Every overlay of the machine with the base its descriptor records, current chains and retained levels.</summary>
        public static IEnumerable<(string Overlay, string Base)> Pairs(VmConfig config)
        {
            foreach (var disk in config.Disks)
            {
                var chain = disk.ChainFromTop;
                for (var level = 0; level < chain.Count - 1; level++)
                    yield return (config.ResolvePath(chain[level]), config.ResolvePath(chain[level + 1]));
                foreach (var retained in disk.RetainedImages)
                {
                    if (!string.IsNullOrWhiteSpace(retained.FileName) && !string.IsNullOrWhiteSpace(retained.BackingFileName))
                        yield return (config.ResolvePath(retained.FileName), config.ResolvePath(retained.BackingFileName));
                }
            }
        }

        /// <summary>
        /// Rewrites the headers that do not name the recorded base as <see cref="For"/> would. Machine stopped: QEMU holds
        /// the images of a running one. Returns how many were rewritten; a failure is logged and the rest go on.
        /// </summary>
        public static async Task<int> RepairAsync(VmConfig config, QemuImgService images, Action<string> log,
            CancellationToken cancellationToken = default)
        {
            var rewritten = 0;
            foreach (var (overlay, expected) in Pairs(config).Distinct().ToList())
            {
                if (string.Equals(Path.GetFullPath(overlay), Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase)
                    || !File.Exists(overlay) || !File.Exists(expected))
                    continue;
                try
                {
                    var current = (await images.GetInfoAsync(overlay, cancellationToken).ConfigureAwait(false)).BackingFile;
                    // No base in the header: the descriptor and the file disagree on what this is; nothing is invented.
                    if (string.IsNullOrEmpty(current))
                        continue;
                    var wanted = For(config, overlay, expected);
                    if (string.Equals(current, wanted, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var format = (await images.GetInfoAsync(expected, cancellationToken).ConfigureAwait(false)).Format;
                    await images.RebaseUnsafeAsync(overlay, wanted, format, cancellationToken).ConfigureAwait(false);
                    rewritten++;
                    log($"Backing of {Path.GetFileName(overlay)}: '{current}' -> '{wanted}' (as the descriptor records it).");
                }
                catch (Exception ex) when (ex is QemuImgException or DiskPasswordException or IOException or System.Text.Json.JsonException)
                {
                    log($"Backing of {Path.GetFileName(overlay)} left as it is: {ex.Message}");
                }
            }
            return rewritten;
        }
    }
}
