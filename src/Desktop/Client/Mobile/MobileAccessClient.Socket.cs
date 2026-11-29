using System.Net.Sockets;
using System.Runtime.Versioning;
using RTXLens.Contracts.Mobile;
using RTXLens.Contracts.Platform;

namespace RTXLens.Client.Mobile;

public sealed partial class MobileAccessClient
{
    [SupportedOSPlatform("linux")]
    private async Task<MobileAccessResponse> SendSocketAsync(MobileAccessRequest request, CancellationTokenSource deadline)
    {
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(MobileAccessSocket.GetPath(debug)), deadline.Token);
        }
        catch (SocketException error)
        {
            throw new IOException("The local RTX Lens service does not expose Mobile Access. Check that the updated service is running.", error);
        }

        // The live service runs as root; a debug service runs as the signed-in user.
        if (LinuxPlatform.PeerUserId(socket) != (debug ? LinuxPlatform.UserId : 0))
        {
            throw new UnauthorizedAccessException("The Mobile Access channel does not belong to the expected RTX Lens service account.");
        }

        await using var stream = new NetworkStream(socket);
        return await ExchangeAsync(stream, request, deadline);
    }
}
