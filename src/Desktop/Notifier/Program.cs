using Avalonia;
using RTXLens.App.Platform;
using RTXLens.WarningUI;

namespace RTXLens.Notifier;

internal static class Program
{
    internal const string ChannelName = DesktopBuild.InstanceName + ".Notifier";

    [STAThread]
    private static void Main(string[] args)
    {
        var preview = args is ["--preview"];

        if (OperatingSystem.IsLinux())
        {
            RunLinux(args, preview);
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var instance = new Mutex(false, @"Local\" + ChannelName, out var first);
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + ChannelName + ".Preview");

        if (!first)
        {
            if (preview)
            {
                signal.Set();
            }
            return;
        }
        if (preview)
        {
            signal.Set();
        }

        Run(args, signal);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    private static void RunLinux(string[] args, bool preview)
    {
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

        Run(args, signal);
    }

    private static void Run(string[] args, EventWaitHandle signal)
    {
        PreviewSignal = signal;
        AppBuilder.Configure<NotifierApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    internal static EventWaitHandle PreviewSignal { get; private set; } = null!;
}
