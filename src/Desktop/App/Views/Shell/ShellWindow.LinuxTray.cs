using RTXLens.App.Platform.Tray;

namespace RTXLens.App.Views.Shell;

internal sealed partial class ShellWindow
{
    /// <summary>Returns false when the window has no X11 handle, which keeps desktop integration off.</summary>
    private bool TryInitializeLinuxTray()
    {
        if (!OperatingSystem.IsLinux() || TryGetPlatformHandle() is not { HandleDescriptor: "XID" })
        {
            return false;
        }

        try
        {
            _tray = new LinuxTrayService(RestoreWindow, OpenSettingsFromTray, ExitFromTray);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException)
        {
            System.Diagnostics.Debug.WriteLine(error);
        }

        return true;
    }

    private void OpenSettingsFromTray()
    {
        RestoreWindow();
        Navigate(Page.Settings);
    }

    private void ExitFromTray()
    {
        _exitFromTray = true;
        Close();
    }
}
