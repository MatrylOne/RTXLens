using RTXLens.Presentation.Settings;

namespace RTXLens.WarningUI;

public static class WarningSoundPlayer
{
    public static void Stop()
    {
        if (OperatingSystem.IsLinux())
        {
            LinuxSoundPlayer.Stop();
        }
    }

    public static void Play(AppPreferences prefs, string directory, bool loop)
    {
        var stock = Path.Combine(AppContext.BaseDirectory, "Sounds");
        var path = prefs.WarningSound == "Custom" ? Path.Combine(directory, "warning-custom.wav")
            : Path.Combine(stock, prefs.WarningSound + ".mp3");
        if (OperatingSystem.IsLinux())
        {
            LinuxSoundPlayer.Play(File.Exists(path) ? path : Path.Combine(stock, "Warning1.mp3"), prefs.WarningSoundVolume, loop);
        }
    }
}
