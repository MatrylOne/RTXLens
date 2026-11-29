using System.ComponentModel;
using System.Diagnostics;

namespace RTXLens.Service.Services;

internal sealed class LinuxWarningShutdown : IWarningShutdown
{
    public ShutdownOutcome Request()
    {
        using var process = Process.Start(CreateStartInfo()) ?? throw new InvalidOperationException("Could not start the system shutdown command.");
        try
        {
            if (!process.WaitForExit(5000))
            {
                return ShutdownOutcome.Unconfirmed;
            }

            return process.ExitCode == 0 ? ShutdownOutcome.Accepted : ShutdownOutcome.Rejected;
        }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception)
        {
            return ShutdownOutcome.Unconfirmed;
        }
    }

    internal static ProcessStartInfo CreateStartInfo()
    {
        var start = new ProcessStartInfo("/usr/bin/systemctl")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Like shutdown.exe without /f on a service request, this lets systemd stop units cleanly.
        // Without --check-inhibitors=no, logind lets any inhibitor lock veto the poweroff, and a rejected protective shutdown is not retried.
        start.ArgumentList.Add("--check-inhibitors=no");
        start.ArgumentList.Add("poweroff");
        return start;
    }
}
