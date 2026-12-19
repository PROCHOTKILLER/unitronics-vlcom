using System.Globalization;
using Vlcom.Core.Ascii;

namespace Vlcom.Core.Transport;

/// <summary>Transport decorator that logs TX/RX frames (the <c>--trace</c> option).</summary>
/// <remarks>
/// [INTENT AND RATIONALE] The frame trace is meant for diagnostics; it goes to the sink passed in the
/// constructor (in the CLI: stderr), so it does not mix with the JSON result on stdout.
/// </remarks>
public sealed class TracingPcomTransport : IPcomTransport
{
    private readonly IPcomTransport _inner;
    private readonly Action<string> _sink;

    /// <summary>Creates the decorator; takes ownership of <paramref name="inner"/>.</summary>
    /// <param name="inner">The wrapped transport.</param>
    /// <param name="sink">Sink for trace lines.</param>
    public TracingPcomTransport(IPcomTransport inner, Action<string> sink)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(sink);
        _inner = inner;
        _sink = sink;
    }

    /// <inheritdoc/>
    public async Task<string> SendAsciiAsync(string frame, bool isIdempotent, CancellationToken cancellationToken)
    {
        _sink("TX " + PcomAsciiCodec.Escape(frame));
        try
        {
            string reply = await _inner.SendAsciiAsync(frame, isIdempotent, cancellationToken).ConfigureAwait(false);
            _sink("RX " + PcomAsciiCodec.Escape(reply));
            return reply;
        }
        catch (PcomCommunicationException ex)
        {
            _sink("ERR " + ex.Message);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<byte[]> SendBinaryAsync(ReadOnlyMemory<byte> payload, bool isIdempotent, CancellationToken cancellationToken)
    {
        _sink("TX [bin] " + Convert.ToHexString(payload.Span));
        try
        {
            byte[] reply = await _inner.SendBinaryAsync(payload, isIdempotent, cancellationToken).ConfigureAwait(false);
            _sink("RX [bin] " + Convert.ToHexString(reply) + " (" + reply.Length.ToString(CultureInfo.InvariantCulture) + " B)");
            return reply;
        }
        catch (PcomCommunicationException ex)
        {
            _sink("ERR " + ex.Message);
            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _inner.Dispose();

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _inner.DisposeAsync();
}
