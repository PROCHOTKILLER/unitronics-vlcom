namespace Vlcom.Core.Transport;

/// <summary>Shared retry loop of the transports.</summary>
internal static class PcomRetry
{
    private const int BackoffMilliseconds = 100;

    /// <summary>
    /// Runs the operation; after a <see cref="PcomCommunicationException"/> it retries only idempotent operations.
    /// </summary>
    /// <typeparam name="T">Result type.</typeparam>
    /// <param name="isIdempotent">Whether the operation is a read.</param>
    /// <param name="retries">Number of additional attempts.</param>
    /// <param name="operation">A single attempt.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public static async Task<T> RunAsync<T>(
        bool isIdempotent,
        int retries,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        // [ARCHITECTURE AND ADR] A write (isIdempotent = false) gets exactly one attempt.
        int maxAttempts = isIdempotent ? 1 + Math.Max(0, retries) : 1;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await operation(cancellationToken).ConfigureAwait(false);
            }
            catch (PcomCommunicationException) when (attempt < maxAttempts)
            {
                await Task.Delay(BackoffMilliseconds * attempt, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
