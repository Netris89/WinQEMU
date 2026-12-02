using WinQEMU.Core.Qemu;
using Xunit;

namespace WinQEMU.Core.Tests
{
    public class ProcessRunnerTests
    {
        private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

        [Fact]
        public async Task OutputIsComplete()
        {
            var result = await ProcessRunner.RunAsync(Cmd, new[] { "/c", "echo one& echo two" });

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("one", result.StandardOutput);
            Assert.Contains("two", result.StandardOutput);
        }

        /// <summary>
        /// The line callback runs on a thread of the pool: an exception from it, left to escape, would end the test host
        /// here, and WinQEMU with every running QEMU in the application.
        /// </summary>
        [Fact]
        public async Task ACallbackThatThrowsLosesNothingElse()
        {
            var calls = 0;
            var result = await ProcessRunner.RunAsync(Cmd, new[] { "/c", "echo one& echo two" },
                onOutputLine: _ =>
                {
                    Interlocked.Increment(ref calls);
                    throw new InvalidOperationException("progress parsing failed");
                });

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("two", result.StandardOutput);
            Assert.Equal(2, calls);
        }
    }
}
