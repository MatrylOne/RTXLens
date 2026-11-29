using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;

namespace RTXLens.App.Platform.Tray;

/// <summary>StatusNotifierItem tray icon provided by Avalonia.</summary>
[SupportedOSPlatform("linux")]
internal sealed class LinuxTrayService : ITray
{
    private readonly TrayIcon _icon;

    public bool IsAvailable { get; }

    public LinuxTrayService(Action show, Action settings, Action exit)
    {
        var menu = new NativeMenu();
        menu.Add(Item("Open RTX Lens", show));
        menu.Add(Item("Settings", settings));
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(Item("Exit", exit));

        _icon = new TrayIcon
        {
            Icon = new WindowIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "monitor.ico")),
            ToolTipText = DesktopBuild.WindowTitle,
            Menu = menu
        };
        _icon.Clicked += (_, _) => show();

        TrayIcon.SetIcons(Application.Current!, [_icon]);

        // Without a tray host the icon is invisible, so the window must not be hidden into it.
        IsAvailable = HasTrayHost();
    }

    private static NativeMenuItem Item(string header, Action action)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) => action();
        return item;
    }

    private static bool HasTrayHost()
    {
        try
        {
            var start = new ProcessStartInfo("busctl") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "--user", "status", "org.kde.StatusNotifierWatcher" })
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start);
            if (process is null)
            {
                return false;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            return process.WaitForExit(2000) && process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (Application.Current is { } application)
        {
            TrayIcon.SetIcons(application, []);
        }

        _icon.Dispose();
    }
}
