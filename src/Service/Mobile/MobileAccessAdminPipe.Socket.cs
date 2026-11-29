using System.Net.Sockets;
using System.Runtime.Versioning;
using RTXLens.Contracts.Platform;
using RTXLens.Core.Diagnostics;

namespace RTXLens.Service.Mobile;

internal sealed partial class MobileAccessAdminPipe
{
    /// <summary>Clients served at once, so one stalled client cannot hold up the channel.</summary>
    private const int MaxSocketClients = 4;

    private async Task ServeSocketAsync(CancellationToken stoppingToken)
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        // Root, the service account and the one desktop user chosen at install time may administer pairing.
        uint? administrator = uint.TryParse(Environment.GetEnvironmentVariable("RTXLENS_ADMIN_UID"), out var configured) ? configured : null;

        using var slots = new SemaphoreSlim(MaxSocketClients);
        try
        {
            await ListenOnSocketAsync(administrator, slots, stoppingToken);
        }
        finally
        {
            // Accepted clients end when the stopping token fires, so taking every slot waits for them.
            for (var i = 0; i < MaxSocketClients; i++)
            {
                await slots.WaitAsync();
            }

            DeleteSocket();
        }
    }

    [SupportedOSPlatform("linux")]
    private async Task ListenOnSocketAsync(uint? administrator, SemaphoreSlim slots, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var directory = Path.GetDirectoryName(pipeName)!;
                Directory.CreateDirectory(directory);
                File.Delete(pipeName);

                using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                listener.Bind(new UnixDomainSocketEndPoint(pipeName));

                // The service group may connect. Access is still decided by the peer credentials in ServeClientAsync.
                File.SetUnixFileMode(pipeName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite);
                listener.Listen(MaxSocketClients);

                while (!stoppingToken.IsCancellationRequested)
                {
                    await slots.WaitAsync(stoppingToken);

                    Socket client;
                    try
                    {
                        client = await listener.AcceptAsync(stoppingToken);
                    }
                    catch
                    {
                        slots.Release();
                        throw;
                    }

                    _ = ServeClientAsync(client, administrator, slots, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SocketException)
            {
                await ReportUnavailableAsync(stoppingToken);
            }
        }
    }

    [SupportedOSPlatform("linux")]
    private async Task ServeClientAsync(Socket client, uint? administrator, SemaphoreSlim slots, CancellationToken stoppingToken)
    {
        try
        {
            using (client)
            {
                var peer = LinuxPlatform.PeerUserId(client);
                if (peer != 0 && peer != LinuxPlatform.UserId && peer != administrator)
                {
                    return;
                }

                await using var stream = new NetworkStream(client);
                await ServeAsync(stream, stoppingToken);
            }
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // One client's failure must not stop the listener.
            logger.LogActivity(LogLevel.Warning, "mobile.admin-client-failed", "Mobile access",
                "A mobile access setup client failed. The channel stays available.");
        }
        finally
        {
            slots.Release();
        }
    }

    private void DeleteSocket()
    {
        try
        {
            File.Delete(pipeName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The next start removes a stale socket before binding.
        }
    }

    private async Task ReportUnavailableAsync(CancellationToken stoppingToken)
    {
        logger.LogActivity(LogLevel.Warning, "mobile.admin-pipe-unavailable", "Mobile access",
            "The mobile access setup channel is unavailable. The service will retry.");

        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
    }
}
