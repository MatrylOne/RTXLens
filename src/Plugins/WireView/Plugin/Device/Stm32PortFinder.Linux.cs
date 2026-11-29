namespace RTXLens.Plugins.WireView.Device;

internal static class Stm32PortFinder
{
    private const string VendorId = "0483";
    private const string ProductId = "5740";

    public static List<string> FindMatchingComPorts() => FindLinuxPorts("/sys/class/tty", "/dev");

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

                if (current is not null && Matches(Path.Combine(current.FullName, "idVendor"), VendorId)
                    && Matches(Path.Combine(current.FullName, "idProduct"), ProductId))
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
}
