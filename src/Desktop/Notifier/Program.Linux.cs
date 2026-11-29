using System.Runtime.Versioning;
using Avalonia;
using RTXLens.App.Platform;
using RTXLens.WarningUI;

namespace RTXLens.Notifier;

internal static class Program
{
    internal const string ChannelName = DesktopBuild.InstanceName + ".Notifier";

    [STAThread]
    [SupportedOSPlatform("linux")]
    private static void Main(string[] args)
    {
        var preview = args is ["--preview"];

        using var channel = LinuxLocalChannel.TryClaim(ChannelName);
        if (channel is null)
        {
            if (preview)
            {
                LinuxLocalChannel.TrySend(ChannelName, "preview");
            }
            return;
        }

        using var signal = new EventWaitHandle(preview, EventResetMode.AutoReset);
        channel.Listen(_ => signal.Set());

        PreviewSignal = signal;
        AppBuilder.Configure<NotifierApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    internal static EventWaitHandle PreviewSignal { get; private set; } = null!;
}
