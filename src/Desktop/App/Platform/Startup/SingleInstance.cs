using RTXLens.WarningUI;

namespace RTXLens.App.Platform.Startup;

internal sealed class SingleInstance : IDisposable
{
    private const string Activate = "activate";
    private const string Warnings = "warnings";

    // Windows uses named kernel objects. Linux has no named events, so it uses a local socket.
    private readonly Mutex? _mutex;
    private readonly EventWaitHandle? _activation;
    private readonly EventWaitHandle? _warnings;
    private readonly LinuxLocalChannel? _channel;
    private readonly string _name;
    private RegisteredWaitHandle? _activationListener;
    private RegisteredWaitHandle? _warningListener;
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
            IsFirst = _channel is not null;
            return;
        }

        var name = @"Local\" + _name;
        _mutex = new Mutex(false, name, out var created);
        IsFirst = created;

        if (OperatingSystem.IsWindows())
        {
            _warnings = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Warnings");
            _activation = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Activate");
        }
    }

    public void RequestWarnings() => Request(Warnings, _warnings);

    public void RequestActivation() => Request(Activate, _activation);

    private void Request(string command, EventWaitHandle? signal)
    {
        if (OperatingSystem.IsLinux())
        {
            LinuxLocalChannel.TrySend(_name, command);
        }
        else
        {
            signal?.Set();
        }
    }

    public void ListenForWarnings(Action show)
    {
        _showWarnings = show;
        _warningListener = Listen(_warnings, show);
    }

    public void ListenForActivation(Action activate)
    {
        _activate = activate;
        _activationListener = Listen(_activation, activate);
    }

    private RegisteredWaitHandle? Listen(EventWaitHandle? signal, Action action)
    {
        if (OperatingSystem.IsLinux())
        {
            _channel?.Listen(command => (command == Warnings ? _showWarnings : _activate)?.Invoke());
            return null;
        }

        return signal is null ? null : ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => action(), null,
            Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _activationListener?.Unregister(null);
        _warningListener?.Unregister(null);

        _warnings?.Dispose();
        _activation?.Dispose();
        _mutex?.Dispose();

        if (OperatingSystem.IsLinux())
        {
            _channel?.Dispose();
        }
    }
}
