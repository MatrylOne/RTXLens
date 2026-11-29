using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using RTXLens.Plugins.GenericNvidia.Contracts.Devices;

namespace RTXLens.Hardware.Nvidia;

/// <summary>
/// Reads the ASUS Astral pin sensor through i2c-dev. The Linux NVAPI library has no I2C entry point,
/// so this issues the same read the Windows path does: GPU I2C port 1, address 0x2B, 24 bytes from register 0x80.
/// </summary>
[SupportedOSPlatform("linux")]
internal static partial class LinuxAstralI2cReader
{
    private const nuint I2cRdwr = 0x0707;
    private const ushort ReadFlag = 0x0001;
    private const ushort SensorAddress = 0x2B;
    private const byte PinRegister = 0x80;

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Message
    {
        public ushort Address, Flags, Length;
        public byte* Buffer;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Transfer
    {
        public Message* Messages;
        public uint Count;
    }

    [DllImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    private static extern unsafe int Ioctl(int descriptor, nuint request, Transfer* transfer);

    [GeneratedRegex(@"^NVIDIA i2c adapter 1 at (?<bus>[0-9a-f]+):(?<slot>[0-9a-f]+)\.", RegexOptions.IgnoreCase)]
    private static partial Regex AdapterName();

    public static unsafe NvidiaSensor[] ReadPins(string deviceId)
    {
        if (!NvidiaPciIdentity.TryParse(deviceId, out var identity) || !NvidiaPciIdentity.IsAstral(identity.SubsystemId)
            || FindAdapter(identity.Bus, identity.Slot) is not { } path)
        {
            return [];
        }

        try
        {
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

            var register = PinRegister;
            var frame = stackalloc byte[24];
            var messages = stackalloc Message[2];

            messages[0] = new Message { Address = SensorAddress, Length = 1, Buffer = &register };
            messages[1] = new Message { Address = SensorAddress, Flags = ReadFlag, Length = 24, Buffer = frame };

            var transfer = new Transfer { Messages = messages, Count = 2 };

            return Ioctl((int)handle.DangerousGetHandle(), I2cRdwr, &transfer) == 2
                ? AstralBoard.DecodePins(new ReadOnlySpan<byte>(frame, 24))
                : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static string? FindAdapter(uint bus, uint slot)
    {
        const string root = "/sys/class/i2c-dev";
        if (!Directory.Exists(root))
        {
            return null;
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(root, "i2c-*"))
        {
            try
            {
                var match = AdapterName().Match(File.ReadAllText(Path.Combine(entry, "name")));
                if (match.Success
                    && uint.Parse(match.Groups["bus"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) == bus
                    && uint.Parse(match.Groups["slot"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) == slot)
                {
                    return "/dev/" + Path.GetFileName(entry);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The adapter disappeared while it was being enumerated.
            }
        }

        return null;
    }
}
