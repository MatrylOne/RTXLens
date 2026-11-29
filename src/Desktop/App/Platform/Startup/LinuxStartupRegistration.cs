using System.Runtime.Versioning;

namespace RTXLens.App.Platform.Startup;

/// <summary>XDG autostart entry for the signed-in user.</summary>
[SupportedOSPlatform("linux")]
internal static class LinuxStartupRegistration
{
    internal static string EntryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "autostart", "rtxlens.desktop");

    public static void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(EntryPath);
            return;
        }

        var executable = Path.Combine(AppContext.BaseDirectory, "RTXLens.App");

        Directory.CreateDirectory(Path.GetDirectoryName(EntryPath)!);
        File.WriteAllText(EntryPath, $"""
            [Desktop Entry]
            Type=Application
            Name=RTX Lens
            Comment=GPU power, pin currents and temperatures
            Exec="{executable}"
            Icon=rtxlens
            Terminal=false

            """);
    }
}
