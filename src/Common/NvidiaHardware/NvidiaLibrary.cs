using System.Runtime.InteropServices;

namespace RTXLens.Hardware.Nvidia;

internal static class NvidiaLibrary
{
    internal static bool TryLoadNvml(out nint library)
    {
        library = 0;
        if (OperatingSystem.IsLinux())
        {
            return NativeLibrary.TryLoad("libnvidia-ml.so.1", out library);
        }

        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var libraryPath = Path.Combine(Environment.SystemDirectory, "nvml.dll");
        if (NativeLibrary.TryLoad(libraryPath, out library))
        {
            return true;
        }

        libraryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvml.dll");
        return NativeLibrary.TryLoad(libraryPath, out library);
    }

    internal static bool TryLoadNvApi(out nint library)
    {
        library = 0;
        if (OperatingSystem.IsLinux())
        {
            return NativeLibrary.TryLoad("libnvidia-api.so.1", out library);
        }

        return OperatingSystem.IsWindows() && NativeLibrary.TryLoad(Path.Combine(Environment.SystemDirectory, "nvapi64.dll"), out library);
    }
}
