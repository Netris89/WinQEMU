using System.Diagnostics;
using WinQEMU.Core.Models;
using WinQEMU.Core.Qemu;

namespace WinQEMU.Core.Tests;

/// <summary>
/// Overlays whose header names their base absolutely, as QEMU writes a live snapshot's, made to follow the descriptor
/// (BackingNames), against the real qemu-img and qemu-io (skipped without QEMU).
/// </summary>
[Trait("Category", "Integration")]
public sealed class BackingNameTests : IAsyncLifetime
{
    private const long Size = 16L << 20;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "winqemu-backing-" + Guid.NewGuid().ToString("N"));
    private QemuImgService? _images;
    private string _qemuIo = string.Empty;
    private readonly List<string> _log = new();

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_root);
        if ((await QemuLocator.DetectAsync()).Installation is { } installation)
        {
            _images = new QemuImgService(installation);
            _qemuIo = Path.Combine(Path.GetDirectoryName(installation.QemuImgPath)!, "qemu-io.exe");
            if (!File.Exists(_qemuIo))
                _images = null;
        }
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_root, true);
        return Task.CompletedTask;
    }

    private string Io(string image, string command)
    {
        using var process = Process.Start(new ProcessStartInfo(_qemuIo)
        {
            ArgumentList = { "-c", command, image },
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        })!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return output;
    }

    private static bool Reads(string output) =>
        !output.Contains("failed", StringComparison.OrdinalIgnoreCase) && !output.Contains("Could not", StringComparison.OrdinalIgnoreCase)
        && !output.Contains("No such", StringComparison.OrdinalIgnoreCase);

    /// <summary>A machine as a live snapshot leaves it: disk0.qcow2 under an overlay whose header names it absolutely.</summary>
    private async Task<VmConfig> MachineIn(string folder, byte pattern)
    {
        Directory.CreateDirectory(folder);
        var basePath = Path.Combine(folder, "disk0.qcow2");
        var overlay = Path.Combine(folder, "disk0-Avant.qcow2");
        await _images!.CreateAsync(basePath, DiskFormat.Qcow2, Size);
        Io(basePath, $"write -P 0x{pattern:x2} 0 1M");
        await _images.CreateAsync(overlay, DiskFormat.Qcow2, Size, backingFile: basePath);
        Assert.Equal(basePath, (await _images.GetInfoAsync(overlay)).BackingFile);

        var config = new VmConfig { FolderPath = folder };
        var disk = new DiskConfig { Id = "disk0", FileName = "disk0.qcow2", Format = DiskFormat.Qcow2 };
        disk.PushOverlay("disk0-Avant.qcow2");
        config.Disks.Add(disk);
        return config;
    }

    private static VmConfig At(VmConfig config, string folder)
    {
        var copy = new VmConfig { FolderPath = folder };
        foreach (var disk in config.Disks)
            copy.Disks.Add(disk);
        return copy;
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
    }

    [Fact]
    public async Task A_moved_library_starts_reading_its_own_base()
    {
        if (_images is null)
            return;
        var original = Path.Combine(_root, "C", "Debian");
        var config = await MachineIn(original, 0x5a);
        var moved = Path.Combine(_root, "D", "Debian");
        CopyFolder(original, moved);
        Directory.Delete(original, true);
        var overlay = Path.Combine(moved, "disk0-Avant.qcow2");
        Assert.False(Reads(Io(overlay, "read -P 0x5a 0 1M")));

        var rewritten = await BackingNames.RepairAsync(At(config, moved), _images, _log.Add);

        Assert.Equal(1, rewritten);
        Assert.Equal("disk0.qcow2", (await _images.GetInfoAsync(overlay)).BackingFile);
        Assert.True(Reads(Io(overlay, "read -P 0x5a 0 1M")));
    }

    [Fact]
    public async Task A_copied_library_no_longer_reads_the_original()
    {
        if (_images is null)
            return;
        var original = Path.Combine(_root, "C", "Debian");
        var config = await MachineIn(original, 0x5a);
        var copied = Path.Combine(_root, "D", "Debian");
        CopyFolder(original, copied);
        // The original's base changes afterwards (a snapshot merged into it, say).
        Io(Path.Combine(original, "disk0.qcow2"), "write -P 0x11 0 1M");
        var overlay = Path.Combine(copied, "disk0-Avant.qcow2");
        Assert.True(Reads(Io(overlay, "read -P 0x11 0 1M")), "before: the copy reads the original's base");

        await BackingNames.RepairAsync(At(config, copied), _images, _log.Add);

        Assert.True(Reads(Io(overlay, "read -P 0x5a 0 1M")));
        // The original is left as it was, and its own repair only makes its name relative.
        Assert.Equal(1, await BackingNames.RepairAsync(config, _images, _log.Add));
        Assert.True(Reads(Io(Path.Combine(original, "disk0-Avant.qcow2"), "read -P 0x11 0 1M")));
    }

    /// <summary>
    /// The worst of it: on a copied library never started since, merging a snapshot (qemu-img commit follows the header)
    /// wrote into the original's disk. The images the shell gets for a stopped machine come repaired.
    /// </summary>
    [Fact]
    public async Task Merging_a_snapshot_of_a_copy_never_writes_into_the_original()
    {
        if (_images is null)
            return;
        var original = Path.Combine(_root, "C", "Debian");
        var config = await MachineIn(original, 0x5a);
        var copied = Path.Combine(_root, "D", "Debian");
        CopyFolder(original, copied);
        Io(Path.Combine(copied, "disk0-Avant.qcow2"), "write -P 0x77 0 1M");

        var manager = new WinQEMU.Core.Services.VmManager(new WinQEMU.Core.Services.AppSettings { LibraryRoot = Path.Combine(_root, "lib") });
        await manager.InitializeAsync();
        var copy = At(config, copied);
        var images = await manager.ImagesForAsync(copy);
        await images.CommitAsync(Path.Combine(copied, "disk0-Avant.qcow2"));

        Assert.True(Reads(Io(Path.Combine(original, "disk0.qcow2"), "read -P 0x5a 0 1M")), "the original's disk is untouched");
        Assert.True(Reads(Io(Path.Combine(copied, "disk0.qcow2"), "read -P 0x77 0 1M")), "the merge went into the copy's own disk");
    }

    [Fact]
    public async Task A_second_repair_rewrites_nothing()
    {
        if (_images is null)
            return;
        var config = await MachineIn(Path.Combine(_root, "Debian"), 0x5a);

        Assert.Equal(1, await BackingNames.RepairAsync(config, _images, _log.Add));
        Assert.Equal(0, await BackingNames.RepairAsync(config, _images, _log.Add));
    }

    [Fact]
    public async Task A_base_outside_the_machine_folder_is_named_absolutely()
    {
        if (_images is null)
            return;
        var images = Path.Combine(_root, "Images");
        Directory.CreateDirectory(images);
        var basePath = Path.Combine(images, "deb.qcow2");
        await _images.CreateAsync(basePath, DiskFormat.Qcow2, Size);
        var folder = Path.Combine(_root, "Debian");
        Directory.CreateDirectory(folder);
        var overlay = Path.Combine(folder, "disk0-Avant.qcow2");
        await _images.CreateAsync(overlay, DiskFormat.Qcow2, Size, backingFile: Path.Combine("..", "Images", "deb.qcow2"));
        var config = new VmConfig { FolderPath = folder };
        var disk = new DiskConfig { Id = "disk0", FileName = basePath, Format = DiskFormat.Qcow2 };
        disk.PushOverlay("disk0-Avant.qcow2");
        config.Disks.Add(disk);

        await BackingNames.RepairAsync(config, _images, _log.Add);

        Assert.Equal(basePath, (await _images.GetInfoAsync(overlay)).BackingFile);
    }

    [Fact]
    public void Names_are_relative_inside_the_folder_and_absolute_outside()
    {
        var config = new VmConfig { FolderPath = @"C:\qemu\Debian" };
        Assert.Equal("disk0.qcow2", BackingNames.For(config, @"C:\qemu\Debian\disk0-A.qcow2", @"C:\qemu\Debian\disk0.qcow2"));
        Assert.Equal(@"E:\img\deb.qcow2", BackingNames.For(config, @"C:\qemu\Debian\disk0-A.qcow2", @"E:\img\deb.qcow2"));
        // A folder whose name only starts the same is not inside.
        Assert.Equal(@"C:\qemu\Debian2\disk0.qcow2", BackingNames.For(config, @"C:\qemu\Debian\disk0-A.qcow2", @"C:\qemu\Debian2\disk0.qcow2"));
    }
}
