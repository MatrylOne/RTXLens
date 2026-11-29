using System.Globalization;

namespace RTXLens.Contracts.Platform;

public static class SystemUptime
{
    /// <summary>
    /// Time since boot. On Linux, Environment.TickCount64 stops while the machine is suspended, so the
    /// kernel's CLOCK_BOOTTIME value from /proc/uptime is used instead; it keeps counting through suspend.
    /// </summary>
    public static TimeSpan Current
    {
        get
        {
            if (!OperatingSystem.IsLinux())
            {
                return TimeSpan.FromMilliseconds(Environment.TickCount64);
            }

            try
            {
                return TryParse(File.ReadAllText("/proc/uptime"), out var uptime)
                    ? uptime
                    : TimeSpan.FromMilliseconds(Environment.TickCount64);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return TimeSpan.FromMilliseconds(Environment.TickCount64);
            }
        }
    }

    public static bool TryParse(string text, out TimeSpan uptime)
    {
        uptime = default;
        var fields = text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length == 0 || !double.TryParse(fields[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
        {
            return false;
        }

        if (!double.IsFinite(seconds) || seconds < 0 || seconds >= TimeSpan.MaxValue.TotalSeconds)
        {
            return false;
        }

        uptime = TimeSpan.FromSeconds(seconds);
        return true;
    }
}
