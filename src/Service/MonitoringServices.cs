using RTXLens.Core.Configuration;
using RTXLens.Core;
using RTXLens.Core.Plugins;
using RTXLens.Core.Streaming;
using RTXLens.Service.Configuration;
using RTXLens.Service.Diagnostics;
using RTXLens.Service.Services;
using RTXLens.Service.Utilities;

namespace RTXLens.Service;

public static class MonitoringServices
{
    public static IServiceCollection AddMonitoringCore(this IServiceCollection services, IConfiguration configuration, bool debugInstance = false)
    {
        var defaultDirectory = debugInstance
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RTXLens.Debug")
            : Contracts.Platform.LinuxPlatform.MachineDataDirectory;

        var configurationPath = Path.GetFullPath(configuration["RuntimeConfiguration:FilePath"] ?? Path.Combine(defaultDirectory, "appsettings.json"));

        services.AddSingleton(new RuntimeConfigurationFile(configurationPath));
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new MonitoringServiceLifetime(TimeProvider.System));
        services.AddSingleton(_ => new SensorStateStore([]));
        services.AddSingleton<SensorStreamHub>();
        services.AddKeyedSingleton<SensorStreamHub>(Contracts.Monitoring.ServiceRoutes.WarningStream);
        services.AddSingleton<PluginRuntimeManager>();
        services.AddSingleton<HardwareCatalog>();
        services.AddSingleton<ActivityLoggerProvider>();
        services.AddSingleton<ILoggerProvider>(provider => provider.GetRequiredService<ActivityLoggerProvider>());
        services.AddLogging(logging => logging.AddFilter<ActivityLoggerProvider>(null, LogLevel.Information));
        services.AddSingleton<ServiceLogJournal>();
        services.AddSingleton<RuntimeConfigurationService>();
        services.AddSingleton<IRuntimeConfiguration>(provider => provider.GetRequiredService<RuntimeConfigurationService>());
        services.AddHostedService<ServiceLogJournal>(provider => provider.GetRequiredService<ServiceLogJournal>());
        services.AddHostedService(provider => provider.GetRequiredService<RuntimeConfigurationService>());
        services.AddSingleton<ActiveSettingsProfileState>();

        // Windows keeps profiles beside the installed desktop app; /opt is read-only for them on Linux.
        var debugProfiles = debugInstance || !OperatingSystem.IsWindows() ? Path.Combine(Path.GetDirectoryName(configurationPath)!, "profiles") : null;

        services.AddSingleton(provider => new SettingsProfileStore(configuration, provider.GetRequiredService<ILogger<SettingsProfileStore>>(), debugProfiles));
        services.AddSingleton<ProfileGpuDiscovery>();
        services.AddHostedService(provider => provider.GetRequiredService<ProfileGpuDiscovery>());
        services.AddSingleton<SettingsProfileResolver>();
        services.AddSingleton<DeviceWarningProfileStore>();
        if (OperatingSystem.IsWindows())
        {
            services.AddSingleton<IWarningShutdown, WindowsWarningShutdown>();
        }
        else
        {
            services.AddSingleton<IWarningShutdown, LinuxWarningShutdown>();
        }
        services.AddSingleton<WarningShutdownCoordinator>();
        services.AddSingleton<DebugPowerSimulation>();
        services.AddSingleton<WarningPowerService>();
        services.AddHostedService(provider => provider.GetRequiredService<WarningPowerService>());
        services.AddSingleton<SafeguardJournalService>();

        if (!debugInstance)
        {
            // Only the installed service should consume the machine-wide Afterburner job queue.
            services.AddHostedService(provider => provider.GetRequiredService<SafeguardJournalService>());
        }

        services.AddSingleton<MonitoringActivity>();
        services.AddHostedService<SnapshotBroadcastService>();
        services.AddHostedService<HardwareDiscoveryService>();
        services.AddSingleton<IServiceRestart, ServiceRestart>();

        return services;
    }
}
