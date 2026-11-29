using System.Runtime.InteropServices;

namespace RTXLens.Plugins.WireView.Device;

internal static class Stm32PortFinder
{
    private const string VendorId = "VID_0483";
    private const string ProductId = "PID_5740";

    public static List<string> FindMatchingComPorts()
    {
        var matchingComPorts = new List<string>();

        if (OperatingSystem.IsLinux())
        {
            return FindLinuxPorts("/sys/class/tty", "/dev");
        }

        if (!OperatingSystem.IsWindows())
        {
            return matchingComPorts;
        }

        var allClassesPresent = WindowsSetupApi.SetupDiGetClassDevsAllClassesPresent();

        if (WindowsSetupApi.IsInvalidHandle(allClassesPresent))
        {
            return matchingComPorts;
        }

        try
        {
            var deviceInfoData = new SpDeviceInfoData()
            {
                CbSize = (uint)Marshal.SizeOf<SpDeviceInfoData>()
            };

            for (uint memberIndex = 0; WinApi.SetupDiEnumDeviceInfo(allClassesPresent, memberIndex, ref deviceInfoData); ++memberIndex)
            {
                var registryPropertyMultiSz = WindowsSetupApi.TryGetDeviceRegistryPropertyMultiSz(allClassesPresent, ref deviceInfoData, 1U);
                if (registryPropertyMultiSz == null || registryPropertyMultiSz.Length == 0 || !HardwareIdsContainVidPid(registryPropertyMultiSz, VendorId, ProductId))
                {
                    continue;
                }

                var registryPropertyString = WindowsSetupApi.TryGetDeviceRegistryPropertyString(allClassesPresent, ref deviceInfoData, 12U);
                if (string.IsNullOrWhiteSpace(registryPropertyString))
                {
                    continue;
                }

                var fromFriendlyName = TryExtractComPortFromFriendlyName(registryPropertyString);

                if (!string.IsNullOrWhiteSpace(fromFriendlyName))
                {
                    matchingComPorts.Add(fromFriendlyName);
                }
            }
        }
        finally
        {
            WinApi.SetupDiDestroyDeviceInfoList(allClassesPresent);
        }

        return matchingComPorts;
    }

    internal static List<string> FindLinuxPorts(string ttyClass, string deviceRoot)
    {
        var ports = new List<string>();
        if (!Directory.Exists(ttyClass))
        {
            return ports;
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(ttyClass, "ttyACM*").Order(StringComparer.Ordinal))
        {
            try
            {
                // The class entry links into the device tree. The nearest ancestor with a vendor ID is the USB device.
                var node = new DirectoryInfo(entry);
                var current = (DirectoryInfo?)(node.ResolveLinkTarget(returnFinalTarget: true) as DirectoryInfo ?? node);

                while (current is not null && !File.Exists(Path.Combine(current.FullName, "idVendor")))
                {
                    current = current.Parent;
                }

                if (current is not null && Matches(Path.Combine(current.FullName, "idVendor"), "0483")
                    && Matches(Path.Combine(current.FullName, "idProduct"), "5740"))
                {
                    ports.Add(Path.Combine(deviceRoot, Path.GetFileName(entry)));
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The device was unplugged while it was being enumerated.
            }
        }

        return ports;

        static bool Matches(string path, string expected) =>
            File.Exists(path) && File.ReadAllText(path).Trim().Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HardwareIdsContainVidPid(string[] hardwareIds, string vid, string pid) => hardwareIds.Any(hardwareId =>
        !string.IsNullOrWhiteSpace(hardwareId) && hardwareId.Contains(vid, StringComparison.OrdinalIgnoreCase) && hardwareId.Contains(pid, StringComparison.OrdinalIgnoreCase));

    private static string? TryExtractComPortFromFriendlyName(string friendlyName)
    {
        var comIndex = friendlyName.LastIndexOf("(COM", StringComparison.OrdinalIgnoreCase);

        if (comIndex < 0)
        {
            return null;
        }

        var closingParenthesisIndex = friendlyName.IndexOf(')', comIndex);
        return closingParenthesisIndex <= comIndex ? null : friendlyName.Substring(comIndex + 1, closingParenthesisIndex - comIndex - 1);
    }
}