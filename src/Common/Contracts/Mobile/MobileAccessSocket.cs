using RTXLens.Contracts.Platform;

namespace RTXLens.Contracts.Mobile;

/// <summary>Linux counterpart of the Windows named pipe used to administer Mobile Access.</summary>
public static class MobileAccessSocket
{
    public static string GetPath(bool debug) => debug
        ? Path.Combine(LinuxPlatform.UserRuntimeDirectory, "rtxlens-debug", "mobile-admin.sock")
        : "/run/rtxlens/mobile-admin.sock";
}
