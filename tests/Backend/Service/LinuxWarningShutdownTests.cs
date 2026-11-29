using RTXLens.Service.Services;
using RTXLens.Tests.Infrastructure;

namespace RTXLens.Tests.Service;

internal static class LinuxWarningShutdownTests
{
    public static void Run(TestRunner runner) => runner.Run(PoweroffIgnoresInhibitorsThroughSystemctl);

    private static void PoweroffIgnoresInhibitorsThroughSystemctl()
    {
        // Only the arguments are checked; the process is never started.
        var start = LinuxWarningShutdown.CreateStartInfo();

        TestAssert.Equal("/usr/bin/systemctl", start.FileName);
        TestAssert.Equal("--check-inhibitors=no,poweroff", string.Join(",", start.ArgumentList));
    }
}
