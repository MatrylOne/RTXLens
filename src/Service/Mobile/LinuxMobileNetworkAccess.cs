using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace RTXLens.Service.Mobile;

/// <summary>Opens the listener port through ufw. Automatic UPnP forwarding is not available on Linux.</summary>
internal sealed class LinuxMobileNetworkAccess : IMobileNetworkAccess
{
    private const string Firewall = "/usr/sbin/ufw";

    public void Apply(MobileNetworkRules rules)
    {
        if (rules.OpenFirewall)
        {
            Run("The firewall rule could not be added. Run the service as root, or allow the port manually.",
                "allow", Port(rules), "comment", "RTX Lens Mobile Access");
        }

        if (rules.PortForwarding is not null)
        {
            throw new MobileNetworkException("Automatic UPnP forwarding is not available on Linux. Configure forwarding on the router manually.",
                new PlatformNotSupportedException());
        }
    }

    public void Remove(MobileNetworkRules rules)
    {
        if (rules.OpenFirewall)
        {
            Run("The previous firewall rule could not be removed.", "delete", "allow", Port(rules));
        }
    }

    private static string Port(MobileNetworkRules rules) => rules.LocalPort.ToString(CultureInfo.InvariantCulture) + "/tcp";

    private static void Run(string message, params string[] arguments)
    {
        // Without ufw there is no firewall for this app to manage.
        if (!File.Exists(Firewall))
        {
            return;
        }

        try
        {
            var start = new ProcessStartInfo(Firewall) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start) ?? throw new InvalidOperationException(message);
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit(15000))
            {
                process.Kill(entireProcessTree: true);
                throw new InvalidOperationException(message);
            }

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(message);
            }
        }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception)
        {
            throw new MobileNetworkException(message, error);
        }
    }
}
