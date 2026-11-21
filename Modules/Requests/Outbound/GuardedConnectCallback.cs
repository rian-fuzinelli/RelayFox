using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace RelayFox.Api.Modules.Requests.Outbound;

internal sealed class BlockedDestinationException(string host, IPAddress address)
    : Exception($"Destination '{host}' resolves to the blocked address {address}.");

internal sealed class GuardedConnectCallback(DestinationPolicy policy)
{
    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host.Trim('[', ']');
        var addresses = IPAddress.TryParse(host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, cancellationToken);

        if (!policy.IsHostAllowlisted(host))
        {
            var blocked = addresses.FirstOrDefault(address => !policy.IsAllowed(address));
            if (blocked is not null)
            {
                throw new BlockedDestinationException(host, blocked);
            }
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
