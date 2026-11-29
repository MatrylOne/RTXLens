using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using RTXLens.Contracts.Platform;

namespace RTXLens.WarningUI;

/// <summary>
/// Linux replacement for named events: the first process holds a lock file and listens on a Unix socket,
/// later processes send it a short command. Both live in the user's private runtime directory.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxLocalChannel : IDisposable
{
    private readonly FileStream _lock;
    private readonly Socket _listener;
    private readonly string _socketPath;
    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _gate = new();
    private readonly List<string> _pending = [];
    private Action<string>? _handler;

    private LinuxLocalChannel(FileStream held, Socket listener, string socketPath)
    {
        _lock = held;
        _listener = listener;
        _socketPath = socketPath;
        _ = ListenAsync();
    }

    private static string PathFor(string name, string extension) => Path.Combine(LinuxPlatform.UserRuntimeDirectory, name + extension);

    /// <summary>Returns null when another process already owns the name.</summary>
    public static LinuxLocalChannel? TryClaim(string name)
    {
        Directory.CreateDirectory(LinuxPlatform.UserRuntimeDirectory);

        FileStream held;
        try
        {
            held = new FileStream(PathFor(name, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }

        var socketPath = PathFor(name, ".sock");
        File.Delete(socketPath);

        var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(socketPath));
        listener.Listen(4);

        return new LinuxLocalChannel(held, listener, socketPath);
    }

    public static bool TrySend(string name, string command)
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) { SendTimeout = 1000 };
            socket.Connect(new UnixDomainSocketEndPoint(PathFor(name, ".sock")));
            socket.Send(Encoding.ASCII.GetBytes(command));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    /// <summary>Delivers commands to the handler, including any that arrived before it was attached.</summary>
    public void Listen(Action<string> handler)
    {
        string[] pending;
        lock (_gate)
        {
            _handler = handler;
            pending = [.. _pending];
            _pending.Clear();
        }

        foreach (var command in pending)
        {
            handler(command);
        }
    }

    private async Task ListenAsync()
    {
        var buffer = new byte[64];
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var client = await _listener.AcceptAsync(_stop.Token);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                deadline.CancelAfter(TimeSpan.FromSeconds(1));

                var length = await client.ReceiveAsync(buffer.AsMemory(), deadline.Token);
                var command = Encoding.ASCII.GetString(buffer, 0, length);

                Action<string>? handler;
                lock (_gate)
                {
                    handler = _handler;
                    if (handler is null)
                    {
                        _pending.Add(command);
                    }
                }

                handler?.Invoke(command);
            }
            catch (Exception error) when (error is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                // A client that stalls or disconnects is ignored; cancellation ends the loop.
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Dispose();
        File.Delete(_socketPath);
        _lock.Dispose();
        _stop.Dispose();
    }
}
