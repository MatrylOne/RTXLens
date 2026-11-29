using RTXLens.Service.Configuration;
using RTXLens.Service.Mobile;
using RTXLens.Service.Services;

namespace RTXLens.Service;

/// <summary>Linux registrations. Each method leaves the service collection unchanged on Windows.</summary>
internal static class LinuxServices
{
    /// <summary>Warning shutdown through systemctl. Registered last, so it replaces the Windows implementation.</summary>
    public static IServiceCollection AddLinuxPlatform(this IServiceCollection services)
    {
        if (OperatingSystem.IsLinux())
        {
            services.AddSingleton<IWarningShutdown, LinuxWarningShutdown>();
        }

        return services;
    }

    /// <summary>File-based mobile state and ufw firewall rules. There is no DPAPI or registry store on Linux.</summary>
    public static IServiceCollection AddLinuxMobileAccess(this IServiceCollection services)
    {
        services.AddSingleton<IMobileAccessStore>(provider => new FileMobileAccessStore(Path.Combine(
            Path.GetDirectoryName(provider.GetRequiredService<RuntimeConfigurationFile>().Path)!, "mobile-access.json")));
        services.AddSingleton<IMobileNetworkAccess, LinuxMobileNetworkAccess>();

        return services;
    }
}
