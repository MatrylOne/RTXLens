using System.Diagnostics;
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
    private const int MaxPending = 16;
    private static readonly TimeSpan AcceptBackoff = TimeSpan.FromSeconds(1);

    private readonly FileStream _lock;
    private readonly Socket _listener;
    private readonly string _socketPath;
    // Not disposed: the listen loop may still hold the token while Dispose cancels it.
    private readonly CancellationTokenSource _stop = new();
    private readonly CancellationToken _stopped;
    private readonly Lock _gate = new();
    private readonly List<string> _pending = [];
    private Action<string>? _handler;
    private int _disposed;

    private LinuxLocalChannel(FileStream held, Socket listener, string socketPath)
    {
        _lock = held;
        _listener = listener;
        _socketPath = socketPath;
        _stopped = _stop.Token;
        _ = ListenAsync();
    }

    private static string PathFor(string name, string extension) => Path.Combine(LinuxPlatform.EnsureUserRuntimeDirectory(), name + extension);

    /// <summary>Returns null when another process already owns the name.</summary>
    public static LinuxLocalChannel? TryClaim(string name)
    {
        FileStream held;
        try
        {
            held = new FileStream(PathFor(name, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            // Another process holds the lock. Permission errors are not caught here: they are real failures.
            return null;
        }

        var socketPath = PathFor(name, ".sock");
        Socket? listener = null;
        try
        {
            File.Delete(socketPath);

            listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            listener.Bind(new UnixDomainSocketEndPoint(socketPath));
            listener.Listen(4);

            return new LinuxLocalChannel(held, listener, socketPath);
        }
        catch
        {
            listener?.Dispose();
            held.Dispose();
            throw;
        }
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
            Deliver(handler, command);
        }
    }

    private async Task ListenAsync()
    {
        var buffer = new byte[64];
        while (!_stopped.IsCancellationRequested)
        {
            Socket client;
            try
            {
                client = await _listener.AcceptAsync(_stopped);
            }
            catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException || _stopped.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                // A persistent accept failure would otherwise spin the loop.
                Debug.WriteLine($"Local channel accept failed: {error.Message}");
                try
                {
                    await Task.Delay(AcceptBackoff, _stopped);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                continue;
            }

            using (client)
            {
                int length;
                try
                {
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stopped);
                    deadline.CancelAfter(TimeSpan.FromSeconds(1));
                    length = await client.ReceiveAsync(buffer.AsMemory(), deadline.Token);
                }
                catch (Exception error) when (error is SocketException or IOException or OperationCanceledException)
                {
                    // A client that stalls or disconnects is ignored; cancellation ends the loop on the next check.
                    continue;
                }

                if (length == 0)
                {
                    continue;
                }

                Dispatch(Encoding.ASCII.GetString(buffer, 0, length));
            }
        }
    }

    private void Dispatch(string command)
    {
        Action<string>? handler;
        lock (_gate)
        {
            handler = _handler;
            if (handler is null)
            {
                if (_pending.Count < MaxPending)
                {
                    _pending.Add(command);
                }
                else
                {
                    Debug.WriteLine("Local channel dropped a command because no listener is attached.");
                }

                return;
            }
        }

        // Outside the lock so a handler that calls back into the channel cannot deadlock.
        Deliver(handler, command);
    }

    private static void Deliver(Action<string> handler, string command)
    {
        try
        {
            handler(command);
        }
        catch (Exception error)
        {
            Debug.WriteLine($"Local channel handler failed: {error}");
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _stop.Cancel();
        _listener.Dispose();
        File.Delete(_socketPath);
        _lock.Dispose();
    }
}
