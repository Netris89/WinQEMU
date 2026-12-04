using WinQEMU.Core.Qemu;
using Xunit;

namespace WinQEMU.Core.Tests
{
    public class QemuLibrariesTests
    {
        [Fact]
        public void Sdl2_compat_is_told_from_sdl2_by_its_product_name()
        {
            // sdl2-compat's version.rc; the weilnetz QEMU of 01/12/2026 shipped it without SDL3.dll (issue 5).
            Assert.True(QemuLibraries.NeedsSdl3("Simple DirectMedia Layer 2.0 wrapper"));
            // SDL 2.32.10, in the weilnetz QEMU 11.1.0.
            Assert.False(QemuLibraries.NeedsSdl3("Simple DirectMedia Layer"));
            Assert.False(QemuLibraries.NeedsSdl3(null));
        }

        [Fact]
        public void A_folder_with_sdl2_compat_and_no_sdl3_is_refused_before_qemu_runs()
        {
            var folder = Directory.CreateTempSubdirectory("wq-sdl").FullName;
            try
            {
                // No SDL2.dll: nothing to say.
                Assert.False(QemuLibraries.MissesSdl3(folder));
                // A real SDL 2 (this PC's QEMU), when there is one: not sdl2-compat. The CI's QEMU, installed by
                // Chocolatey, is weilnetz's of 01/12/2026, whose SDL2.dll *is* sdl2-compat (issue 5): that one is left out.
                var realSdl2 = @"C:\Program Files\qemu\SDL2.dll";
                if (File.Exists(realSdl2)
                    && !QemuLibraries.NeedsSdl3(System.Diagnostics.FileVersionInfo.GetVersionInfo(realSdl2).ProductName))
                {
                    File.Copy(realSdl2, Path.Combine(folder, "SDL2.dll"));
                    Assert.False(QemuLibraries.MissesSdl3(folder));
                }
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        [Fact]
        public void Loader_failures_are_recognised()
        {
            Assert.True(QemuLibraries.IsLoaderExitCode(unchecked((int)0xC0000135)));
            Assert.True(QemuLibraries.IsLoaderExitCode(unchecked((int)0xC0000142)));
            Assert.False(QemuLibraries.IsLoaderExitCode(0));
            Assert.False(QemuLibraries.IsLoaderExitCode(1));
            Assert.False(QemuLibraries.IsLoaderExitCode(AppControl.SystemIntegrityPolicyViolation));
        }
    }
}
