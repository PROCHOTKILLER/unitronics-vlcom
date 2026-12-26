using System.Globalization;
using System.IO.Ports;
using System.Text;
using Vlcom.Core.Ascii;
using Vlcom.Core.Resources;

namespace Vlcom.Core.Transport;

/// <summary>Serial port settings.</summary>
/// <param name="PortName">Port name, e.g. <c>COM3</c>.</param>
/// <param name="BaudRate">Baud rate (57600 by default in the configuration).</param>
/// <param name="SerialParity">Parity.</param>
/// <param name="DataBits">Number of data bits.</param>
/// <param name="SerialStopBits">Number of stop bits.</param>
public sealed record PcomSerialSettings(
    string PortName,
    int BaudRate,
    Parity SerialParity = Parity.None,
    int DataBits = 8,
    StopBits SerialStopBits = StopBits.One);

/// <summary>PCOM ASCII transport over a serial port: the frame ends with a CR character.</summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] A binary frame over a serial port has its own framing, which will be added together with the binary
/// codec (stage E1); until then <see cref="SendBinaryAsync"/> throws <see cref="NotSupportedException"/>.
/// [WARNINGS AND CONSEQUENCES] Cancelling a port read does not interrupt the operation in the port driver, so after every
/// error the port is closed and reopened on the next request.
/// </remarks>
public sealed class SerialPcomTransport : IPcomTransport
{
    private const int MaxFrameLength = 4096;

    private readonly PcomSerialSettings _settings;
    private readonly PcomTransportOptions _options;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SerialPort? _port;
    private bool _disposed;

    /// <summary>Creates the transport; the port is opened on the first request.</summary>
    /// <param name="settings">Port, baud rate, parity.</param>
    /// <param name="options">Timeout and number of retries.</param>
    public SerialPcomTransport(PcomSerialSettings settings, PcomTransportOptions options)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.PortName);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.BaudRate, 1);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        _settings = settings;
        _options = options;
    }

    /// <inheritdoc/>
    public async Task<string> SendAsciiAsync(string frame, bool isIdempotent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await PcomRetry.RunAsync(
                isIdempotent,
                _options.Retries,
                token => ExchangeOnceAsync(frame, token),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public Task<byte[]> SendBinaryAsync(ReadOnlyMemory<byte> payload, bool isIdempotent, CancellationToken cancellationToken) =>
        throw new NotSupportedException(CoreText.Transport_SerialBinaryUnsupported);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _port?.Dispose();
        _port = null;
        _gate.Dispose();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    private static async Task<string> ReadFrameAsync(Stream stream, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[1];
        var text = new StringBuilder();
        while (true)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).AsTask()
                .WaitAsync(cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new IOException(CoreText.Transport_SerialEndOfStream);
            }

            char c = (char)buffer[0];
            if (c == PcomAsciiCodec.FrameEnd)
            {
                return text.ToString();
            }

            // Characters before '/' are line noise; a response frame always starts with '/'.
            if (text.Length == 0 && c != '/')
            {
                continue;
            }

            if (text.Length >= MaxFrameLength)
            {
                throw new PcomProtocolException(PcomProtocolErrorKind.FrameTooLong, CoreText.Protocol_SerialFrameTooLong);
            }

            text.Append(c);
        }
    }

    private async Task<string> ExchangeOnceAsync(string frame, CancellationToken cancellationToken)
    {
        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attemptCts.CancelAfter(_options.Timeout);
        CancellationToken token = attemptCts.Token;

        try
        {
            SerialPort port = EnsureOpen();
            port.DiscardInBuffer();
            await port.BaseStream.WriteAsync(Encoding.ASCII.GetBytes(frame).AsMemory(), token).ConfigureAwait(false);
            return await ReadFrameAsync(port.BaseStream, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ClosePort();
            throw new PcomCommunicationException(
                PcomCommunicationFailure.Timeout,
                TextFormat.Format(
                    CoreText.Transport_Timeout,
                    _options.Timeout.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture),
                    _settings.PortName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or TimeoutException)
        {
            ClosePort();
            throw new PcomCommunicationException(
                PcomCommunicationFailure.Error,
                TextFormat.Format(CoreText.Transport_SerialError, _settings.PortName, ex.Message),
                ex);
        }
        catch (PcomProtocolException)
        {
            ClosePort();
            throw;
        }
        catch (OperationCanceledException)
        {
            ClosePort();
            throw;
        }
    }

    private SerialPort EnsureOpen()
    {
        if (_port is { IsOpen: true } open)
        {
            return open;
        }

        _port?.Dispose();
        _port = null;

        int timeoutMilliseconds = (int)Math.Min(int.MaxValue, _options.Timeout.TotalMilliseconds);
        var port = new SerialPort(_settings.PortName, _settings.BaudRate, _settings.SerialParity, _settings.DataBits, _settings.SerialStopBits)
        {
            ReadTimeout = timeoutMilliseconds,
            WriteTimeout = timeoutMilliseconds,
        };

        try
        {
            port.Open();
        }
        catch
        {
            port.Dispose();
            throw;
        }

        _port = port;
        return port;
    }

    private void ClosePort()
    {
        _port?.Dispose();
        _port = null;
    }
}
