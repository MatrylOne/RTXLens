using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging.EventLog;
using RTXLens.Contracts.Monitoring;
using RTXLens.Core.Diagnostics;
using RTXLens.Service.Diagnostics;
using RTXLens.Plugins.Msi;
using RTXLens.Plugins.GenericNvidia;
using RTXLens.Plugins.GenericNvidia.Endpoints;
using RTXLens.Plugins.Msi.Endpoints;
using RTXLens.Plugins.Asus;
using RTXLens.Plugins.Asus.Endpoints;
using RTXLens.Plugins.WireView;
using RTXLens.Plugins.WireView.Endpoints;
using RTXLens.Service;
using RTXLens.Service.Endpoints;
using RTXLens.Service.Mobile;

var builder = WebApplication.CreateSlimBuilder(args);
#if DEBUG
var debugInstance = true;
#else
var debugInstance = false;
#endif

if (!debugInstance)
{
    builder.Host.UseWindowsService(options => options.ServiceName = WindowsServiceIdentity.Name);
}

builder.Logging.ClearProviders();
if (!debugInstance && OperatingSystem.IsWindows())
{
    var eventViewer = new ActivityEventLogProvider(new EventLogSettings
    {
        SourceName = WindowsServiceIdentity.Name,
        Filter = (_, level) => level >= LogLevel.Warning
    });
    builder.Services.AddSingleton(eventViewer);
    builder.Logging.AddProvider(eventViewer);
}

if (Environment.GetEnvironmentVariable("JOURNAL_STREAM") is not null && OperatingSystem.IsLinux())
{
    builder.Logging.AddSystemdConsole();
}
else if (!WindowsServiceHelpers.IsWindowsService())
{
    builder.Logging.AddConsole();
}

if (OperatingSystem.IsLinux())
{
    // journald keeps everything the console prints; per-request framework logs would flood it.
    builder.Logging.AddFilter<Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider>("Microsoft.AspNetCore", LogLevel.Warning);
}

builder.Services.AddMonitoringCore(builder.Configuration, debugInstance);

if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
{
    builder.Services.AddMobileAccess(debugInstance);
}

builder.Services.AddGenericNvidiaPlugin();
builder.Services.AddWireViewPlugin();
builder.Services.AddAsusPlugin();
builder.Services.AddMsiPlugin();

builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().WithMethods("GET", "POST", "PUT").AllowAnyHeader()));

var port = debugInstance ? ServiceEndpoint.DebugPort : ServiceEndpoint.LivePort;
builder.WebHost.ConfigureKestrel(options => options.ListenLocalhost(port));

await using var app = builder.Build();

app.UseLinuxLocalRequestGuard();
app.UseCors().UseWebSockets();
app.MapMonitoringEndpoints();
if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
{
    MobileHistoryEndpoints.MapDesktop(app);
}
app.MapWireViewEndpoints();
app.MapAsusEndpoints();
app.MapGenericNvidiaEndpoints();
app.MapMsiEndpoints();

app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogActivity(LogLevel.Information, "service.ready", "Service", "RTX Lens backend is ready."));
app.Lifetime.ApplicationStopping.Register(() =>
    app.Logger.LogActivity(LogLevel.Information, "service.stopping", "Service", "RTX Lens backend is stopping."));

await app.RunAsync();
