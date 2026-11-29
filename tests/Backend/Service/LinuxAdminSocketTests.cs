using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RTXLens.Contracts.Mobile;
using RTXLens.Core.Streaming;
using RTXLens.Service.Mobile;
using RTXLens.Tests.Infrastructure;

namespace RTXLens.Tests.Service;

[SupportedOSPlatform("linux")]
internal static class LinuxAdminSocketTests
{
    private static readonly UnixFileMode ServiceGroupMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
        | UnixFileMode.GroupRead | UnixFileMode.GroupWrite;

    public static async Task RunAsync(TestRunner runner)
    {
        await runner.RunAsync(StatusRoundTripsThroughSocketAsync);
        await runner.RunAsync(StalledClientDoesNotBlockAnotherClientAsync);
        await runner.RunAsync(SocketIsServiceGroupWritableAndRemovedAtShutdownAsync);
    }

    private static async Task StatusRoundTripsThroughSocketAsync()
    {
        await using var channel = new AdminChannel();
        await channel.StartAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        using var socket = await channel.ConnectAsync(timeout.Token);
        var response = await SendAsync(socket, new MobileAccessRequest(MobileAccessOperation.Status), timeout.Token);

        TestAssert.True(response.Success, response.Error ?? "The status request failed.");
        TestAssert.True(response.Status is not null, "The status response has no status.");
    }

    private static async Task StalledClientDoesNotBlockAnotherClientAsync()
    {
        await using var channel = new AdminChannel();
        await channel.StartAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        // Connects and never sends a request, so the service keeps waiting for it.
        using var stalled = await channel.ConnectAsync(timeout.Token);
        using var socket = await channel.ConnectAsync(timeout.Token);
        var response = await SendAsync(socket, new MobileAccessRequest(MobileAccessOperation.Status), timeout.Token);

        TestAssert.True(response.Success, response.Error ?? "A second client was blocked by a stalled client.");
    }

    private static async Task SocketIsServiceGroupWritableAndRemovedAtShutdownAsync()
    {
        await using var channel = new AdminChannel();
        await channel.StartAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await channel.WaitForSocketAsync(timeout.Token);

        TestAssert.Equal(ServiceGroupMode, File.GetUnixFileMode(channel.SocketPath));

        await channel.StopAsync();
        TestAssert.False(File.Exists(channel.SocketPath), "The socket file should be removed at shutdown.");
    }

    private static async Task<MobileAccessResponse> SendAsync(Socket socket, MobileAccessRequest request, CancellationToken cancellationToken)
    {
        using var stream = new NetworkStream(socket, ownsSocket: false);
        var body = JsonSerializer.SerializeToUtf8Bytes(request, MobileAccessProtocol.Json);
        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(header, body.Length);
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(body, cancellationToken);

        await stream.ReadExactlyAsync(header, cancellationToken);
        var reply = new byte[BinaryPrimitives.ReadInt32LittleEndian(header)];
        await stream.ReadExactlyAsync(reply, cancellationToken);
        return JsonSerializer.Deserialize<MobileAccessResponse>(reply, MobileAccessProtocol.Json)!;
    }

    private sealed class AdminChannel : IAsyncDisposable
    {
        private readonly string _root = Path.Combine("/tmp", "rtxlens-admin-" + Guid.NewGuid().ToString("N")[..12]);
        private readonly SensorStreamHub _hub = new();
        private readonly HttpClient _http = new();
        private readonly MobileAccessService _service;
        private readonly MobileAccessAdminPipe _pipe;
        private bool _stopped;

        public AdminChannel()
        {
            // Kept short: a Unix socket path is limited to about 108 bytes.
            Directory.CreateDirectory(_root);
            SocketPath = Path.Combine(_root, "mobile-admin.sock");

            var clock = TimeProvider.System;
            var pairing = new MobilePairing(new MemoryStore(), clock, NullLogger.Instance);
            pairing.Load();
            var updater = new NoIpUpdater(_http, clock, NullLogger.Instance);
            _service = new MobileAccessService(pairing, _hub, clock, updater, new NoNetwork(),
                NullLogger<MobileAccessService>.Instance, IPAddress.Loopback, debugInstance: true);

            // Status requests never reach the warning actions, so this channel runs without them.
            _pipe = new MobileAccessAdminPipe(SocketPath, _service, pairing, null!, NullLogger<MobileAccessAdminPipe>.Instance);
        }

        public string SocketPath { get; }

        public Task StartAsync() => _pipe.StartAsync(CancellationToken.None);

        public async Task WaitForSocketAsync(CancellationToken cancellationToken)
        {
            while (!File.Exists(SocketPath))
            {
                await Task.Delay(20, cancellationToken);
            }
        }

        public async Task<Socket> ConnectAsync(CancellationToken cancellationToken)
        {
            await WaitForSocketAsync(cancellationToken);

            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                await socket.ConnectAsync(new UnixDomainSocketEndPoint(SocketPath), cancellationToken);
                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        public async Task StopAsync()
        {
            if (_stopped)
            {
                return;
            }

            _stopped = true;
            await _pipe.StopAsync(CancellationToken.None);
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
            _pipe.Dispose();
            _service.Dispose();
            _http.Dispose();
            _hub.Dispose();
            Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class MemoryStore : IMobileAccessStore
    {
        private MobileAccessData _data = MobileAccessData.Empty;

        public MobileAccessData Load() => _data;
        public void Save(MobileAccessData data) => _data = data;
    }

    private sealed class NoNetwork : IMobileNetworkAccess
    {
        public void Apply(MobileNetworkRules rules)
        {
        }

        public void Remove(MobileNetworkRules rules)
        {
        }
    }
}
