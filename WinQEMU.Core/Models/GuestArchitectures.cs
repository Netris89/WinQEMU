using System.Runtime.InteropServices;

namespace WinQEMU.Core.Models
{
    /// <summary>
    /// What one guest processor needs from QEMU: its emulator, the machine WinQEMU builds around it, a processor model
    /// that emulator knows, and its UEFI firmware.
    /// </summary>
    /// <param name="Name">Shown in the interface; technical names, the same in every language.</param>
    /// <param name="IsPc">
    /// A PC machine (q35): VGA, PS/2 keyboard, AHCI for disks and optical drives. Otherwise QEMU's generic 'virt' board,
    /// which has none of them: virtio-gpu, a USB keyboard, optical drives on USB, virtio or NVMe disks.
    /// </param>
    /// <param name="CpuModel">
    /// The model a machine gets when it has none of its own. Each emulator knows only its own: ARM64 machines were given
    /// the PC's, and QEMU stopped on "unable to find CPU model 'qemu64'".
    /// </param>
    /// <param name="UefiCode">Read-only firmware, by the names QEMU's Windows build and the distributions give it.</param>
    /// <param name="UefiVars">The empty variable store copied into each machine's folder.</param>
    /// <param name="Host">The host processor this guest can run on natively (WHPX); null: always emulated.</param>
    public sealed record GuestArchitectureInfo(
        GuestArchitecture Architecture,
        string Name,
        string BinaryName,
        bool IsPc,
        string MachineType,
        string CpuModel,
        IReadOnlyList<string> UefiCode,
        IReadOnlyList<string> UefiVars,
        Architecture? Host);

    public static class GuestArchitectures
    {
        public static IReadOnlyList<GuestArchitectureInfo> All { get; } = new[]
        {
            new GuestArchitectureInfo(GuestArchitecture.X86_64, "x86-64", "qemu-system-x86_64.exe", true, "q35",
                VmConfig.DefaultCpuModel,
                new[] { "edk2-x86_64-code.fd", "OVMF_CODE.fd", "OVMF_CODE_4M.fd" },
                new[] { "edk2-i386-vars.fd", "OVMF_VARS.fd", "OVMF_VARS_4M.fd" },
                System.Runtime.InteropServices.Architecture.X64),

            // 32-bit UEFI (IA32) and a 32-bit processor. This build of qemu-system-i386 has no WHPX: always emulated.
            new GuestArchitectureInfo(GuestArchitecture.I386, "x86 (i386)", "qemu-system-i386.exe", true, "q35",
                "qemu32",
                new[] { "edk2-i386-code.fd" },
                new[] { "edk2-i386-vars.fd" },
                null),

            // Cortex-A72 (ARMv8.0) rather than "max": every ARM64 system runs on it, and "max" is refused under WHPX,
            // which an ARM64 PC would use.
            new GuestArchitectureInfo(GuestArchitecture.Aarch64, "ARM64", "qemu-system-aarch64.exe", false, "virt",
                "cortex-a72",
                new[] { "edk2-aarch64-code.fd", "AAVMF_CODE.fd" },
                new[] { "edk2-arm-vars.fd", "AAVMF_VARS.fd" },
                System.Runtime.InteropServices.Architecture.Arm64),

            // ARMv7 with LPAE (Cortex-A15): what 32-bit ARM distributions build for. The variable store is ARM64's.
            new GuestArchitectureInfo(GuestArchitecture.Arm, "ARMv7", "qemu-system-arm.exe", false, "virt",
                "cortex-a15",
                new[] { "edk2-arm-code.fd" },
                new[] { "edk2-arm-vars.fd" },
                null),

            // OpenSBI, QEMU's default, runs first and hands over to the UEFI firmware in flash.
            new GuestArchitectureInfo(GuestArchitecture.Riscv64, "RISC-V 64", "qemu-system-riscv64.exe", false, "virt",
                "rv64",
                new[] { "edk2-riscv-code.fd" },
                new[] { "edk2-riscv-vars.fd" },
                null),

            new GuestArchitectureInfo(GuestArchitecture.Loongarch64, "LoongArch64", "qemu-system-loongarch64.exe", false, "virt",
                "la464",
                new[] { "edk2-loongarch64-code.fd" },
                new[] { "edk2-loongarch64-vars.fd" },
                null),
        };

        public static GuestArchitectureInfo Of(GuestArchitecture architecture) =>
            All.FirstOrDefault(info => info.Architecture == architecture)
            ?? throw new ArgumentOutOfRangeException(nameof(architecture));
    }
}
