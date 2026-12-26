using System.Globalization;
using System.Net.Sockets;

namespace Polyfills;

/// <summary>Members of .NET 10 that neither .NET Framework 4.8 nor the Polyfill package has.</summary>
/// <remarks>
/// [INTENT AND RATIONALE] The members have the names and parameters of the originals, so the sources stay the same as on
/// the test branch.
/// </remarks>
[Microsoft.CodeAnalysis.Embedded]
internal static class CompatExtensions
{
    extension(float)
    {
        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    extension(int)
    {
        public static int Parse(ReadOnlySpan<char> text, NumberStyles style, IFormatProvider? provider) =>
            int.Parse(text.ToString(), style, provider);
    }

    extension(string text)
    {
        /// <summary>Only the ordinal comparison, which is what <c>Replace(string, string)</c> of .NET Framework does.</summary>
        public string Replace(string oldValue, string? newValue, StringComparison comparison) =>
            comparison == StringComparison.Ordinal
                ? text.Replace(oldValue, newValue)
                : throw new NotSupportedException(comparison.ToString());
    }

    extension(TcpListener listener)
    {
        /// <summary>Accepts a client; cancelling also stops the listener, because the pending accept cannot be ended otherwise.</summary>
        public async Task<TcpClient> AcceptTcpClientAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (cancellationToken.Register(static state => ((TcpListener)state!).Stop(), listener))
            {
                try
                {
                    return await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception ex) when (cancellationToken.IsCancellationRequested
                    && ex is (ObjectDisposedException or SocketException or InvalidOperationException))
                {
                    throw new OperationCanceledException(ex.Message, ex, cancellationToken);
                }
            }
        }
    }
}
