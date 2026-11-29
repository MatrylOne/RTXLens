using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace RTXLens.Contracts.Platform;

public static class LinuxPlatform
{
    private const int SolSocket = 1;
    private const int SoPeerCred = 17;

    /// <summary>Machine-wide state written by the service. systemd sets STATE_DIRECTORY from StateDirectory=.</summary>
    public static string MachineDataDirectory => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RTXLens")
        : Environment.GetEnvironmentVariable("STATE_DIRECTORY") is { Length: > 0 } state ? state : "/var/lib/rtxlens";

    /// <summary>Per-session runtime directory for sockets and locks owned by the signed-in user.</summary>
    public static string UserRuntimeDirectory => Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime
        ? runtime
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RTXLens.Runtime");

    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint GetEffectiveUserId();

    [SupportedOSPlatform("linux")]
    public static uint UserId => GetEffectiveUserId();

    /// <summary>User id of the process on the other end of a Unix socket, as reported by the kernel.</summary>
    [SupportedOSPlatform("linux")]
    public static uint PeerUserId(Socket socket)
    {
        Span<byte> credentials = stackalloc byte[12]; // struct ucred { pid, uid, gid }
        if (socket.GetRawSocketOption(SolSocket, SoPeerCred, credentials) != credentials.Length)
        {
            throw new IOException("The local channel peer could not be identified.");
        }

        return BitConverter.ToUInt32(credentials[4..8]);
    }
}
