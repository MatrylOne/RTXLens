using RTXLens.Contracts.Mobile;
using RTXLens.Service.Mobile;
using RTXLens.Tests.Infrastructure;

namespace RTXLens.Tests.Service;

internal static class LinuxMobileNetworkAccessTests
{
    public static void Run(TestRunner runner)
    {
        runner.Run(AllowsOnlyPrivateNetworksOnThePort);
        runner.Run(DeletesEveryPrivateNetworkRule);
        runner.Run(RejectsUpnpBeforeOpeningTheFirewall);
    }

    private static MobileNetworkRules Rules(bool openFirewall = true, MobilePortForwarding? forwarding = null) =>
        new(Guid.NewGuid(), 8443, openFirewall, forwarding);

    private static void AllowsOnlyPrivateNetworksOnThePort()
    {
        var arguments = LinuxMobileNetworkAccess.AllowArguments(Rules()).Select(args => string.Join(' ', args));

        TestAssert.Equal(
            "allow proto tcp from 10.0.0.0/8 to any port 8443 comment RTX Lens Mobile Access|" +
            "allow proto tcp from 172.16.0.0/12 to any port 8443 comment RTX Lens Mobile Access|" +
            "allow proto tcp from 192.168.0.0/16 to any port 8443 comment RTX Lens Mobile Access",
            string.Join('|', arguments));
    }

    private static void DeletesEveryPrivateNetworkRule()
    {
        var arguments = LinuxMobileNetworkAccess.DeleteArguments(Rules()).Select(args => string.Join(' ', args));

        TestAssert.Equal(
            "delete allow proto tcp from 10.0.0.0/8 to any port 8443|" +
            "delete allow proto tcp from 172.16.0.0/12 to any port 8443|" +
            "delete allow proto tcp from 192.168.0.0/16 to any port 8443",
            string.Join('|', arguments));
    }

    private static void RejectsUpnpBeforeOpeningTheFirewall()
    {
        // The UPnP check runs before any ufw call, so this throws without touching the firewall.
        var access = new LinuxMobileNetworkAccess();
        TestAssert.Throws<MobileNetworkException>(() => access.Apply(Rules(forwarding: new MobilePortForwarding("192.168.1.20", 8443))));
    }
}
