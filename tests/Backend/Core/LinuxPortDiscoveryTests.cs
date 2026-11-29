using RTXLens.Plugins.WireView.Device;
using RTXLens.Tests.Infrastructure;

namespace RTXLens.Tests.Core;

internal static class LinuxPortDiscoveryTests
{
    public static void Run(TestRunner runner) => runner.Run(FindsOnlyStm32VirtualPortsThroughSysfsLinks);

    private static void FindsOnlyStm32VirtualPortsThroughSysfsLinks()
    {
        var root = Directory.CreateTempSubdirectory("rtxlens-sysfs-").FullName;
        try
        {
            var ttyClass = Directory.CreateDirectory(Path.Combine(root, "class", "tty")).FullName;
            AddPort("ttyACM0", "usb1", "0483", "5740");
            AddPort("ttyACM1", "usb2", "2341", "0043");

            var ports = Stm32PortFinder.FindLinuxPorts(ttyClass, "/dev");

            TestAssert.Equal("/dev/ttyACM0", string.Join(",", ports));

            void AddPort(string name, string bus, string vendor, string product)
            {
                // Same shape as sysfs: class entries are relative links into the device tree.
                var device = Directory.CreateDirectory(Path.Combine(root, "devices", bus)).FullName;
                File.WriteAllText(Path.Combine(device, "idVendor"), vendor + "\n");
                File.WriteAllText(Path.Combine(device, "idProduct"), product + "\n");
                Directory.CreateDirectory(Path.Combine(device, bus + ":1.0", "tty", name));
                Directory.CreateSymbolicLink(Path.Combine(ttyClass, name), Path.Combine("..", "..", "devices", bus, bus + ":1.0", "tty", name));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
