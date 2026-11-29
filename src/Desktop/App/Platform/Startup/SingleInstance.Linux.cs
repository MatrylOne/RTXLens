using RTXLens.WarningUI;

namespace RTXLens.App.Platform.Startup;

/// <summary>Linux replacement: a local socket channel instead of named mutex and events.</summary>
internal sealed class SingleInstance : IDisposable
{
    private const string Activate = "activate";
    private const string Warnings = "warnings";

    private readonly LinuxLocalChannel? _channel;
    private readonly string _name;
    private Action? _activate;
    private Action? _showWarnings;

    public bool IsFirst { get; }

    public SingleInstance(bool diagnostic = false)
    {
        _name = $"{DesktopBuild.InstanceName}.{Environment.UserName}";
        if (diagnostic)
        {
            _name += ".SmokeTest";
        }

        if (OperatingSystem.IsLinux())
        {
            _channel = LinuxLocalChannel.TryClaim(_name);
        }

        IsFirst = _channel is not null;
    }

    public void RequestWarnings() => Send(Warnings);

    public void ListenForWarnings(Action show)
    {
        _showWarnings = show;
        Listen();
    }

    public void RequestActivation() => Send(Activate);

    public void ListenForActivation(Action activate)
    {
        _activate = activate;
        Listen();
    }

    private void Send(string command)
    {
        if (OperatingSystem.IsLinux())
        {
            LinuxLocalChannel.TrySend(_name, command);
        }
    }

    private void Listen()
    {
        if (OperatingSystem.IsLinux())
        {
            _channel?.Listen(command => (command == Warnings ? _showWarnings : _activate)?.Invoke());
        }
    }

    public void Dispose()
    {
        if (OperatingSystem.IsLinux())
        {
            _channel?.Dispose();
        }
    }
}
