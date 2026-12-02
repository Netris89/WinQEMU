using System.ComponentModel;

namespace WinQEMU.Core.Qemu
{
    /// <summary>
    /// QEMU refused by Windows code integrity: Smart App Control, or an App Control for Business (WDAC) policy. The QEMU of
    /// weilnetz ships unsigned DLLs (and executables signed by a certificate that expired in 2023), and Smart App Control
    /// lets through only what Microsoft's reputation service or a recognised signature vouches for. Seen in Windows Sandbox,
    /// which enforces Smart App Control (15/11/2026): qemu-system and qemu-img started, then exited with 0xC0E90002 before
    /// printing anything (CodeIntegrity event 3077, libgnutls-30.dll refused). WinQEMU then said only that QEMU was not
    /// found, and the user would look for a QEMU that was installed all along.
    /// </summary>
    public static class AppControl
    {
        /// <summary>STATUS_SYSTEM_INTEGRITY_POLICY_VIOLATION: a DLL the process loads was refused (seen).</summary>
        public const int SystemIntegrityPolicyViolation = unchecked((int)0xC0E90002);

        /// <summary>STATUS_INVALID_IMAGE_HASH: the same refusal as code integrity reports it for an image it cannot verify.</summary>
        public const int InvalidImageHash = unchecked((int)0xC0000428);

        /// <summary>ERROR_SYSTEM_INTEGRITY_POLICY_VIOLATION and ERROR_INVALID_IMAGE_HASH: the executable itself refused at start.</summary>
        private const int StartRefusedByPolicy = 4551;
        private const int StartRefusedHash = 577;

        /// <summary>Whether a process ended this way because code integrity refused one of its files.</summary>
        public static bool IsBlockedExitCode(int exitCode) =>
            exitCode is SystemIntegrityPolicyViolation or InvalidImageHash;

        /// <summary>Whether starting a process failed because code integrity refused the executable.</summary>
        public static bool IsBlockedStart(Exception exception) =>
            exception is Win32Exception { NativeErrorCode: StartRefusedByPolicy or StartRefusedHash };

        /// <summary>
        /// Makes every process this one starts (QEMU, qemu-img) fail at once when Windows refuses one of its DLLs, instead
        /// of showing a box and waiting. The error mode is inherited, and WinQEMU started from the Start menu has none: a
        /// refused DLL then brought up "qemu-img.exe - Bad Image" (a hard-error box drawn by csrss) and the process waited
        /// for a click, its threads in LpcReply. The probe gave up after 10 s and WinQEMU said QEMU "does not run" instead
        /// of blocked by Smart App Control; a machine's start would have waited the same way. With SEM_FAILCRITICALERRORS
        /// the same qemu-img exits with 0xC0E90002 in 0.1 s (both measured in Windows Sandbox, 02/12/2026).
        /// </summary>
        public static void FailLoaderErrorsInChildren()
        {
            const uint SemFailCriticalErrors = 0x0001;
            SetErrorMode(GetErrorMode() | SemFailCriticalErrors);
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint SetErrorMode(uint mode);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetErrorMode();
    }
}
