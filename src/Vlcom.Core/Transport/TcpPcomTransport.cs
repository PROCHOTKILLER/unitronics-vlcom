using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Vlcom.Core.Ascii;
using Vlcom.Core.Resources;

namespace Vlcom.Core.Transport;

/// <summary>
/// PCOM transport over TCP (default port 20256): a 6-byte header followed by an ASCII frame (protocol 101) or a binary one (102).
/// </summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Header: bytes 0-1 transaction ID (LE16, incrementing), byte 2 protocol (101 ASCII / 102 Binary),
/// byte 3 = 0, bytes 4-5 data length (LE16). The response must have bytes 0-3 identical to the request; otherwise it is rejected.
/// Every call is serialized (one request in flight), and after any error the connection is closed,
/// so a late response to an earlier request cannot be mistaken for the current one.
/// The length in the header covers the whole PCOM frame including the trailing CR (example from the documentation: <c>/01RE0020051F</c> + CR
/// = 14 bytes), excluding the TCP header itself. The response is read for exactly the length given in its header.
/// </remarks>
public sealed class TcpPcomTransport : IPcomTransport
{
    private const byte AsciiProtocol = 101;
    private const byte BinaryProtocol = 102;
    private const int HeaderLength = 6;

    private readonly string _host;
    private readonly int _port;
    private readonly PcomTransportOptions _options;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private TcpClient? _client;
    private NetworkStream? _stream;
    private ushort _transactionId;
    private bool _disposed;

    /// <summary>Creates the transport; the connection is established on the first request.</summary>
    /// <param name="host">Host name or IP address.</param>
    /// <param name="port">TCP port.</param>
    /// <param name="options">Timeout and number of retries.</param>
    public TcpPcomTransport(string host, int port, PcomTransportOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        _host = host;
        _port = port;
        _options = options;
    }

    /// <inheritdoc/>
    public async Task<string> SendAsciiAsync(string frame, bool isIdempotent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);

        byte[] reply = await ExchangeAsync(AsciiProtocol, Encoding.ASCII.GetBytes(frame), isIdempotent, cancellationToken)
            .ConfigureAwait(false);
        return Encoding.ASCII.GetString(reply).TrimEnd('\r', '\n');
    }

    /// <inheritdoc/>
    public Task<byte[]> SendBinaryAsync(ReadOnlyMemory<byte> payload, bool isIdempotent, CancellationToken cancellationToken) =>
        ExchangeAsync(BinaryProtocol, payload.ToArray(), isIdempotent, cancellationToken);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stream?.Dispose();
        _client?.Dispose();
        _stream = null;
        _client = null;
        _gate.Dispose();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<byte[]> ExchangeAsync(byte protocol, byte[] payload, bool isIdempotent, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (payload.Length > ushort.MaxValue)
        {
            throw new ArgumentException(CoreText.Transport_FrameTooLarge, nameof(payload));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await PcomRetry.RunAsync(
                isIdempotent,
                _options.Retries,
                token => ExchangeOnceAsync(protocol, payload, token),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<byte[]> ExchangeOnceAsync(byte protocol, byte[] payload, CancellationToken cancellationToken)
    {
        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attemptCts.CancelAfter(_options.Timeout);
        CancellationToken token = attemptCts.Token;

        try
        {
            NetworkStream stream = await EnsureConnectedAsync(token).ConfigureAwait(false);

            _transactionId = unchecked((ushort)(_transactionId + 1));
            byte[] request = new byte[HeaderLength + payload.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(0, 2), _transactionId);
            request[2] = protocol;
            request[3] = 0;
            BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(4, 2), (ushort)payload.Length);
            payload.CopyTo(request, HeaderLength);

            await stream.WriteAsync(request.AsMemory(), token).ConfigureAwait(false);

            byte[] header = new byte[HeaderLength];
            await stream.ReadExactlyAsync(header.AsMemory(), token).ConfigureAwait(false);

            // [ERROR HANDLING AND EDGE CASES]
            // A response with a different transaction ID or protocol is rejected, and the connection is closed.
            if (!header.AsSpan(0, 4).SequenceEqual(request.AsSpan(0, 4)))
            {
                throw new PcomProtocolException(
                    PcomProtocolErrorKind.HeaderMismatch,
                    CoreText.Protocol_HeaderMismatch);
            }

            int length = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(4, 2));
            byte[] body = new byte[length];
            await stream.ReadExactlyAsync(body.AsMemory(), token).ConfigureAwait(false);
            return body;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            CloseConnection();
            throw new PcomCommunicationException(
                PcomCommunicationFailure.Timeout,
                TextFormat.Format(
                    CoreText.Transport_Timeout,
                    _options.Timeout.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture),
                    _host + ":" + _port.ToString(CultureInfo.InvariantCulture)));
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            CloseConnection();
            throw new PcomCommunicationException(
                PcomCommunicationFailure.Error,
                TextFormat.Format(
                    CoreText.Transport_TcpError,
                    _host + ":" + _port.ToString(CultureInfo.InvariantCulture),
                    ex.Message),
                ex);
        }
        catch (PcomProtocolException)
        {
            CloseConnection();
            throw;
        }
        catch (OperationCanceledException)
        {
            CloseConnection();
            throw;
        }
    }

    private async Task<NetworkStream> EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (_stream is not null)
        {
            return _stream;
        }

        var client = new TcpClient { NoDelay = true };
        try
        {
            await client.ConnectAsync(_host, _port, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        _client = client;
        _stream = client.GetStream();
        return _stream;
    }

    private void CloseConnection()
    {
        _stream?.Dispose();
        _client?.Dispose();
        _stream = null;
        _client = null;
    }
}
