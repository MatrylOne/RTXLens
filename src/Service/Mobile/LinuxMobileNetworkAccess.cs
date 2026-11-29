using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace RTXLens.Service.Mobile;

/// <summary>
/// Opens the listener port through ufw, for private IPv4 networks only. Automatic UPnP forwarding is not
/// available on Linux.
/// </summary>
internal sealed class LinuxMobileNetworkAccess : IMobileNetworkAccess
{
    private const string Firewall = "/usr/sbin/ufw";
    private const string Comment = "RTX Lens Mobile Access";
    private const string AddFailed = "The firewall rule could not be added. Run the service as root, or allow the port manually.";
    private const string RemoveFailed = "The previous firewall rule could not be removed.";

    // Phones on the LAN only; the listener is never opened to the internet by this path.
    private static readonly string[] PrivateNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16"];

    public void Apply(MobileNetworkRules rules)
    {
        // Reject before touching the firewall so a failed Apply leaves no rule behind.
        if (rules.PortForwarding is not null)
        {
            throw new MobileNetworkException("Automatic UPnP forwarding is not available on Linux. Configure forwarding on the router manually.",
                new PlatformNotSupportedException());
        }

        if (!rules.OpenFirewall)
        {
            return;
        }

        foreach (var arguments in AllowArguments(rules))
        {
            Run(AddFailed, arguments);
        }
    }

    public void Remove(MobileNetworkRules rules)
    {
        if (!rules.OpenFirewall)
        {
            return;
        }

        // Every network is attempted, so one failed delete does not leave the others behind.
        MobileNetworkException? failure = null;
        foreach (var arguments in DeleteArguments(rules))
        {
            try
            {
                Run(RemoveFailed, arguments);
            }
            catch (MobileNetworkException error)
            {
                failure ??= error;
            }
        }

        if (failure is not null)
        {
            throw new MobileNetworkException(RemoveFailed, failure);
        }
    }

    internal static string[][] AllowArguments(MobileNetworkRules rules)
    {
        var port = Port(rules);
        return [.. PrivateNetworks.Select(network => new[]
        {
            "allow", "proto", "tcp", "from", network, "to", "any", "port", port, "comment", Comment,
        })];
    }

    internal static string[][] DeleteArguments(MobileNetworkRules rules)
    {
        var port = Port(rules);
        return [.. PrivateNetworks.Select(network => new[]
        {
            "delete", "allow", "proto", "tcp", "from", network, "to", "any", "port", port,
        })];
    }

    private static string Port(MobileNetworkRules rules) => rules.LocalPort.ToString(CultureInfo.InvariantCulture);

    private static void Run(string message, string[] arguments)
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
