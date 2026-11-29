using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;

namespace RTXLens.WarningUI;

/// <summary>Plays through PipeWire (pw-play) or PulseAudio (paplay). Looping restarts the player when it exits.</summary>
[SupportedOSPlatform("linux")]
internal static class LinuxSoundPlayer
{
    private static readonly Lock Gate = new();
    private static Process? _current;
    private static int _generation;

    public static void Stop()
    {
        lock (Gate)
        {
            _generation++;
            try
            {
                _current?.Kill();
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception)
            {
                // The player already finished.
            }

            _current = null;
        }
    }

    public static void Play(string path, int volumePercent, bool loop)
    {
        lock (Gate)
        {
            Stop();
            Start(path, Math.Clamp(volumePercent, 0, 100), loop, _generation);
        }
    }

    private static void Start(string path, int volume, bool loop, int generation)
    {
        var pipeWire = Find("pw-play");
        var player = pipeWire ?? Find("paplay")
            ?? throw new IOException("Install pipewire-bin or pulseaudio-utils to play warning sounds.");

        var start = new ProcessStartInfo(player) { UseShellExecute = false, RedirectStandardError = true };
        start.ArgumentList.Add(pipeWire is not null
            ? "--volume=" + (volume / 100d).ToString("0.##", CultureInfo.InvariantCulture)
            : "--volume=" + (volume * 65536 / 100).ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(path);

        try
        {
            var process = new Process { StartInfo = start, EnableRaisingEvents = true };
            var startedAt = Stopwatch.GetTimestamp();

            process.Exited += (_, _) =>
            {
                lock (Gate)
                {
                    // A player that fails immediately must not be restarted in a tight loop.
                    if (loop && generation == _generation && process.ExitCode == 0
                        && Stopwatch.GetElapsedTime(startedAt) > TimeSpan.FromMilliseconds(100))
                    {
                        try
                        {
                            Start(path, volume, loop, generation);
                        }
                        catch (IOException error)
                        {
                            Debug.WriteLine(error);
                        }
                    }
                }

                process.Dispose();
            };

            process.ErrorDataReceived += (_, _) => { };
            process.Start();
            process.BeginErrorReadLine();
            _current = process;
        }
        catch (Win32Exception error)
        {
            throw new IOException("The warning sound player could not start.", error);
        }
    }

    private static string? Find(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin")
        .Split(':', StringSplitOptions.RemoveEmptyEntries)
        .Select(directory => Path.Combine(directory, name))
        .FirstOrDefault(File.Exists);
}
