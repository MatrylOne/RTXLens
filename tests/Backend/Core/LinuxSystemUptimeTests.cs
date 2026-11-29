using System.Globalization;
using RTXLens.Contracts.Platform;
using RTXLens.Tests.Infrastructure;

namespace RTXLens.Tests.Core;

internal static class LinuxSystemUptimeTests
{
    public static void Run(TestRunner runner)
    {
        runner.Run(ParsesFirstFieldOfProcUptime);
        runner.Run(RejectsMalformedUptime);
        runner.Run(CurrentIsCloseToProcUptime);
    }

    private static void ParsesFirstFieldOfProcUptime()
    {
        TestAssert.True(SystemUptime.TryParse("12345.67 999.0\n", out var uptime), "Valid /proc/uptime text should parse.");
        TestAssert.Equal(TimeSpan.FromSeconds(12345.67), uptime);
    }

    private static void RejectsMalformedUptime()
    {
        foreach (var text in new[] { "", "   \n", "abc 1.0", "-1 0", "NaN 0", "Infinity 0", "1e30 0" })
        {
            TestAssert.False(SystemUptime.TryParse(text, out _), $"Malformed uptime '{text.Trim()}' should be rejected.");
        }
    }

    private static void CurrentIsCloseToProcUptime()
    {
        // /proc/uptime is read after Current, so the two agree within a few seconds.
        var before = SystemUptime.Current;
        var fromProc = TimeSpan.FromSeconds(double.Parse(File.ReadAllText("/proc/uptime").Split(' ')[0], CultureInfo.InvariantCulture));
        var difference = (fromProc - before).Duration();

        TestAssert.True(difference < TimeSpan.FromSeconds(5), $"Current differs from /proc/uptime by {difference}.");
    }
}
