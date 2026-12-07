using WinQEMU.Core.Models;

namespace WinQEMU.Core.Qemu
{
    /// <summary>A validated QEMU installation: the binaries and firmware images we can actually use.</summary>
    public sealed class QemuInstallation
    {
        public required string InstallDirectory { get; init; }

        /// <summary>Emulator binary per guest architecture. Missing entries mean that guest type is unavailable.</summary>
        public required IReadOnlyDictionary<GuestArchitecture, string> SystemBinaries { get; init; }

        public required string QemuImgPath { get; init; }

        /// <summary>Version reported by <c>--version</c>, or null when the probe has not run yet.</summary>
        public string? Version { get; init; }

        /// <summary>True when QEMU lists <c>whpx</c> in <c>-accel help</c>: this build can use hardware acceleration.</summary>
        public bool WhpxInBuild { get; init; }

        /// <summary>Windows Hypervisor Platform on this PC, as it stood at detection (Services.HypervisorPlatform).</summary>
        public Services.HypervisorPlatformState Platform { get; init; } = Services.HypervisorPlatformState.Ready;

        /// <summary>
        /// Hardware acceleration is usable: the build has it and Windows runs the hypervisor. What "Automatic" goes by; with
        /// the build alone, a PC without the feature was given WHPX and its machines did not start.
        /// </summary>
        public bool SupportsWhpx
        {
            get => WhpxInBuild && Platform == Services.HypervisorPlatformState.Ready;
            init => WhpxInBuild = value;
        }

        /// <summary>Read-only UEFI firmware per architecture (<see cref="GuestArchitectureInfo.UefiCode"/>).</summary>
        public IReadOnlyDictionary<GuestArchitecture, string> UefiCode { get; init; } = new Dictionary<GuestArchitecture, string>();

        /// <summary>The empty variable store per architecture, copied into each machine's folder.</summary>
        public IReadOnlyDictionary<GuestArchitecture, string> UefiVarsTemplates { get; init; } = new Dictionary<GuestArchitecture, string>();

        /// <summary>x86-64 only: Secure Boot needs SMM, which only the PC has here.</summary>
        public string? UefiCodeX64SecureBoot { get; init; }

        public string? UefiCodeFor(GuestArchitecture architecture, bool secureBoot) =>
            secureBoot
                ? architecture == GuestArchitecture.X86_64 ? UefiCodeX64SecureBoot : null
                : UefiCode.GetValueOrDefault(architecture);

        public string? UefiVarsTemplateFor(GuestArchitecture architecture) => UefiVarsTemplates.GetValueOrDefault(architecture);

        public bool SupportsArchitecture(GuestArchitecture architecture) =>
            SystemBinaries.ContainsKey(architecture);

        public string GetSystemBinary(GuestArchitecture architecture)
        {
            if (SystemBinaries.TryGetValue(architecture, out var path))
                return path;

            throw new QemuNotAvailableException(
                $"This QEMU installation has no emulator for {architecture}. " +
                $"Expected {QemuLocator.SystemBinaryName(architecture)} in {InstallDirectory}.");
        }

        /// <summary>True when UEFI boot can be offered for the given architecture and secure-boot mode.</summary>
        public bool SupportsUefi(GuestArchitecture architecture, bool secureBoot) =>
            UefiCodeFor(architecture, secureBoot) is not null && UefiVarsTemplateFor(architecture) is not null;
    }

    /// <summary>A directory that looked like QEMU but could not be used, with the reason why.</summary>
    /// <param name="BlockedByAppControl">QEMU is there and complete, but Windows refuses to run it (<see cref="AppControl"/>).</param>
    public sealed record RejectedQemuCandidate(string Directory, string Reason, bool BlockedByAppControl = false);

    public sealed class QemuDetectionResult
    {
        public QemuInstallation? Installation { get; init; }

        /// <summary>
        /// Directories that were inspected and turned down. Surfacing these matters: a partial
        /// install (for example the guest-agent package, which ships qemu-ga but no emulator)
        /// looks like success to the user but cannot run a VM.
        /// </summary>
        public IReadOnlyList<RejectedQemuCandidate> Rejected { get; init; } = Array.Empty<RejectedQemuCandidate>();

        public bool Found => Installation is not null;

        /// <summary>
        /// No usable QEMU, and the reason is Windows refusing to run one that is installed: not something to install
        /// again, which is what "not found" would have the user do.
        /// </summary>
        public bool BlockedByAppControl => !Found && Rejected.Any(candidate => candidate.BlockedByAppControl);
    }

    public sealed class QemuNotAvailableException : Exception
    {
        public QemuNotAvailableException(string message) : base(message) { }
    }
}
