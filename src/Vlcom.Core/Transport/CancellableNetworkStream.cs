using System.Net.Sockets;

namespace Vlcom.Core.Transport;

/// <summary>Stream of a TCP connection whose reads and writes end when their token is cancelled.</summary>
/// <remarks>
/// [WARNINGS AND CONSEQUENCES] On .NET Framework a started <see cref="NetworkStream"/> operation ignores its token, so the
/// timeout of a request and Ctrl+C would wait for the controller. Here cancelling closes the connection. It cannot be used
/// afterwards, which is what the transport does anyway after every error.
/// </remarks>
internal sealed class CancellableNetworkStream(NetworkStream stream) : Stream
{
    public override bool CanRead => stream.CanRead;

    public override bool CanSeek => false;

    public override bool CanWrite => stream.CanWrite;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => stream.Read(buffer, offset, count);

    public override void Write(byte[] buffer, int offset, int count) => stream.Write(buffer, offset, count);

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using (CloseWhenCancelled(cancellationToken))
        {
            try
            {
                return await stream.ReadAsync(buffer, offset, count, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsClosedByCancellation(ex, cancellationToken))
            {
                throw new OperationCanceledException(ex.Message, ex, cancellationToken);
            }
        }
    }

    public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using (CloseWhenCancelled(cancellationToken))
        {
            try
            {
                await stream.WriteAsync(buffer, offset, count, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsClosedByCancellation(ex, cancellationToken))
            {
                throw new OperationCanceledException(ex.Message, ex, cancellationToken);
            }
        }
    }

    public override void Flush()
    {
        // A network stream keeps no data of its own, so there is nothing to flush.
    }

    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            stream.Dispose();
        }

        base.Dispose(disposing);
    }

    private CancellationTokenRegistration CloseWhenCancelled(CancellationToken cancellationToken) =>
        cancellationToken.Register(static state => ((NetworkStream)state!).Dispose(), stream);

    // [ERROR HANDLING AND EDGE CASES] Closing the socket ends the pending operation with one of these errors.
    private static bool IsClosedByCancellation(Exception ex, CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested
        && ex is (IOException or ObjectDisposedException or SocketException or InvalidOperationException);
}
