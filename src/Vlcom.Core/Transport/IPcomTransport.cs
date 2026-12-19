namespace Vlcom.Core.Transport;

/// <summary>Timeout and retry settings shared by the transports.</summary>
/// <param name="Timeout">Time limit of a single attempt (connecting, sending, and receiving the response).</param>
/// <param name="Retries">Number of additional attempts; applies only to idempotent operations (reads).</param>
public sealed record PcomTransportOptions(TimeSpan Timeout, int Retries)
{
    /// <summary>Default settings: 2 s and 2 retries.</summary>
    public static PcomTransportOptions Default { get; } = new(TimeSpan.FromSeconds(2), 2);

    /// <summary>Validates the settings.</summary>
    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Timeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegative(Retries);
    }
}

/// <summary>
/// PCOM frame transport (TCP or serial port). One call = one request and one response.
/// </summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Writes are never retried (<c>isIdempotent = false</c>): a duplicated write can change the
/// process state. Retries and the timeout are handled by the transport, so the codec and the client stay stateless.
/// </remarks>
public interface IPcomTransport : IAsyncDisposable, IDisposable
{
    /// <summary>Sends an ASCII frame and returns the response without the trailing CR.</summary>
    /// <param name="frame">Complete request frame with the trailing CR.</param>
    /// <param name="isIdempotent">Whether the operation can safely be retried after a communication error (reads only).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="PcomCommunicationException">No connection, timeout, or I/O error.</exception>
    Task<string> SendAsciiAsync(string frame, bool isIdempotent, CancellationToken cancellationToken);

    /// <summary>Sends a binary frame and returns the response (without the TCP header).</summary>
    /// <param name="payload">Binary frame content.</param>
    /// <param name="isIdempotent">Whether the operation can safely be retried.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="PcomCommunicationException">No connection, timeout, or I/O error.</exception>
    Task<byte[]> SendBinaryAsync(ReadOnlyMemory<byte> payload, bool isIdempotent, CancellationToken cancellationToken);
}
