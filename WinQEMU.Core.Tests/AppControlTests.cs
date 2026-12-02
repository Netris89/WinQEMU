using System.ComponentModel;
using WinQEMU.Core.Qemu;
using Xunit;

namespace WinQEMU.Core.Tests
{
    /// <summary>QEMU refused by Smart App Control is told apart from QEMU missing (AppControl).</summary>
    public class AppControlTests
    {
        [Fact]
        public void ExitCodeSeenInWindowsSandboxIsABlock()
        {
            // qemu-system --version and qemu-img --version under Smart App Control, Windows Sandbox (15/11/2026).
            Assert.True(AppControl.IsBlockedExitCode(unchecked((int)0xC0E90002)));
            Assert.True(AppControl.IsBlockedExitCode(unchecked((int)0xC0000428)));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(-1)]
        [InlineData(unchecked((int)0xC0000135))] // a DLL missing: a broken install, not a refusal
        public void OtherExitCodesAreNot(int exitCode) =>
            Assert.False(AppControl.IsBlockedExitCode(exitCode));

        [Fact]
        public void LoaderErrorsFailInsteadOfShowingABox()
        {
            AppControl.FailLoaderErrorsInChildren();
            Assert.Equal(1u, GetErrorMode() & 1u); // SEM_FAILCRITICALERRORS, inherited by what WinQEMU starts
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetErrorMode();

        [Fact]
        public void ExecutableRefusedAtStartIsABlock()
        {
            Assert.True(AppControl.IsBlockedStart(new Win32Exception(4551)));
            Assert.True(AppControl.IsBlockedStart(new Win32Exception(577)));
            Assert.False(AppControl.IsBlockedStart(new Win32Exception(2))); // file not found
            Assert.False(AppControl.IsBlockedStart(new InvalidOperationException()));
        }

        [Fact]
        public void DetectionSaysBlockedOnlyWhenNothingUsableWasFound()
        {
            var blocked = new RejectedQemuCandidate(@"C:\Program Files\qemu", "blocked", BlockedByAppControl: true);
            var broken = new RejectedQemuCandidate(@"C:\tools\qemu", "does not run");

            Assert.True(new QemuDetectionResult { Rejected = new[] { broken, blocked } }.BlockedByAppControl);
            Assert.False(new QemuDetectionResult { Rejected = new[] { broken } }.BlockedByAppControl);
            Assert.False(new QemuDetectionResult
            {
                Installation = new QemuInstallation
                {
                    InstallDirectory = @"C:\msys64\mingw64\bin",
                    SystemBinaries = new Dictionary<Models.GuestArchitecture, string>(),
                    QemuImgPath = "qemu-img.exe"
                },
                Rejected = new[] { blocked }
            }.BlockedByAppControl);
        }
    }
}
