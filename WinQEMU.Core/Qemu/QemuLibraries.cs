using System.Diagnostics;

namespace WinQEMU.Core.Qemu
{
    /// <summary>
    /// A QEMU folder whose DLLs cannot load, said before QEMU is run. The weilnetz installer of 01/12/2026 (QEMU 11.1.90)
    /// shipped an SDL2.dll that is sdl2-compat, SDL 2's interface over SDL 3, without SDL3.dll (issue 5: the user added
    /// SDL3.dll and QEMU ran). sdl2-compat loads SDL3.dll from its DllMain and, when that fails, shows its own
    /// "Failed loading SDL3 library." box (MessageBoxA, no way to turn it off) and fails the load: running
    /// "qemu-system --version" to check the folder brought up that box, then Windows' "unable to start correctly", and
    /// WinQEMU said only that QEMU "does not run".
    /// </summary>
    public static class QemuLibraries
    {
        /// <summary>The ProductName of sdl2-compat's SDL2.dll (its version.rc); SDL 2's own says "Simple DirectMedia Layer".</summary>
        private const string Sdl2CompatProduct = "Simple DirectMedia Layer 2.0 wrapper";

        /// <summary>Whether this folder's QEMU would fail on a missing SDL3.dll.</summary>
        public static bool MissesSdl3(string qemuDirectory)
        {
            var sdl2 = Path.Combine(qemuDirectory, "SDL2.dll");
            string? product;
            try
            {
                if (!File.Exists(sdl2))
                    return false;
                product = FileVersionInfo.GetVersionInfo(sdl2).ProductName;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
            return NeedsSdl3(product) && !CanLoad("SDL3.dll", qemuDirectory);
        }

        /// <summary>Whether an SDL2.dll with this ProductName is sdl2-compat, which cannot work without SDL3.dll.</summary>
        public static bool NeedsSdl3(string? sdl2ProductName) =>
            sdl2ProductName is not null && sdl2ProductName.Contains(Sdl2CompatProduct, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Whether Windows would find this DLL for a program of that folder: sdl2-compat calls LoadLibraryA("SDL3.dll"),
        /// which looks in the program's folder, System32, Windows, then PATH (the current folder aside: QEMU is started
        /// from the machine's).
        /// </summary>
        private static bool CanLoad(string dll, string programDirectory)
        {
            var places = new List<string> { programDirectory, Environment.SystemDirectory };
            places.Add(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            places.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries));
            foreach (var place in places)
            {
                try
                {
                    if (File.Exists(Path.Combine(place.Trim().Trim('"'), dll)))
                        return true;
                }
                catch (ArgumentException)
                {
                    // A PATH entry with characters a path cannot have.
                }
            }
            return false;
        }

        /// <summary>STATUS_DLL_NOT_FOUND, STATUS_ORDINAL_NOT_FOUND, STATUS_ENTRYPOINT_NOT_FOUND, STATUS_DLL_INIT_FAILED,
        /// STATUS_INVALID_IMAGE_FORMAT: the process ended before main because a DLL did not load.</summary>
        public static bool IsLoaderExitCode(int exitCode) =>
            (uint)exitCode is 0xC0000135 or 0xC0000138 or 0xC0000139 or 0xC0000142 or 0xC000007B;
    }
}
