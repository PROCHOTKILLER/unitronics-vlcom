using System.Net;
using System.Net.Sockets;

namespace Vlcom.Core.Transport;

/// <summary>Opens a TCP connection to a host over IPv4 or IPv6.</summary>
/// <remarks>
/// [WARNINGS AND CONSEQUENCES] On .NET Framework <c>new TcpClient()</c> creates an IPv4 socket, so an IPv6 address would be
/// rejected. Here the host is resolved first, and each of its addresses is tried with a socket of the matching family.
/// </remarks>
internal static class TcpConnector
{
    /// <summary>Connects to the first address of the host that answers.</summary>
    /// <param name="host">Host name or IP address.</param>
    /// <param name="port">TCP port.</param>
    /// <param name="cancellationToken">Cancellation token; it also ends a pending connection attempt.</param>
    public static async Task<TcpClient> ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        IPAddress[] addresses = IPAddress.TryParse(host, out IPAddress? literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host).WaitAsync(cancellationToken).ConfigureAwait(false);

        SocketException? lastError = null;
        foreach (IPAddress address in addresses)
        {
            TcpClient? client = null;
            try
            {
                client = new TcpClient(address.AddressFamily) { NoDelay = true };
                await client.ConnectAsync(address, port, cancellationToken).ConfigureAwait(false);
                return client;
            }
            catch (SocketException ex)
            {
                client?.Dispose();
                lastError = ex;
            }
            catch
            {
                client?.Dispose();
                throw;
            }
        }

        throw lastError ?? new SocketException((int)SocketError.HostNotFound);
    }
}
