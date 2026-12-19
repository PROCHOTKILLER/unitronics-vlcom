using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Vlcom.Core.Ascii;

namespace Vlcom.Tests;

/// <summary>
/// PCOM ASCII test server over TCP on 127.0.0.1 (port chosen by the system). Responds to ID, RC, RB, RW, RNL, RNF.
/// </summary>
/// <remarks>
/// [WARNINGS AND CONSEQUENCES] This is not a reference for controller behavior: it only serves to verify framing,
/// transaction IDs, and error handling in the clients. MF values are written with word swapping, as assumed by the codec.
/// </remarks>
internal sealed class FakePcomTcpServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;

    public FakePcomTcpServer(int unitId = 0)
    {
        UnitId = unitId;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    public int Port { get; }

    public int UnitId { get; }

    public Dictionary<int, bool> Bits { get; } = [];

    public Dictionary<int, ushort> Words { get; } = [];

    public Dictionary<int, uint> DWords { get; } = [];

    /// <summary>MF bit patterns (IEEE 754) before the word swap on the wire.</summary>
    public Dictionary<int, uint> Floats { get; } = [];

    public string IdentityData { get; set; } = "49C3A00200100B";

    public string ClockData { get; set; } = "00301501290401";

    /// <summary>When true, the server reads requests but does not respond.</summary>
    public bool Silent { get; set; }

    /// <summary>When true, the response has a shifted transaction ID.</summary>
    public bool CorruptTransactionId { get; set; }

    public ConcurrentQueue<string> Requests { get; } = new();

    public ConcurrentQueue<ushort> TransactionIds { get; } = new();

    public void Dispose()
    {
        _cts.Cancel();
        _listener.Stop();
        try
        {
            _acceptLoop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // The loop ending through cancellation is expected.
        }

        _cts.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(client, token), token);
        }
    }

    private async Task HandleAsync(TcpClient client, CancellationToken token)
    {
        using (client)
        {
            NetworkStream stream = client.GetStream();
            try
            {
                while (!token.IsCancellationRequested)
                {
                    byte[] header = new byte[6];
                    await stream.ReadExactlyAsync(header.AsMemory(), token);
                    int length = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(4, 2));
                    byte[] body = new byte[length];
                    await stream.ReadExactlyAsync(body.AsMemory(), token);

                    string frame = Encoding.ASCII.GetString(body).TrimEnd('\r', '\n');
                    Requests.Enqueue(frame);
                    TransactionIds.Enqueue(BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(0, 2)));

                    if (Silent)
                    {
                        continue;
                    }

                    byte[] reply = Encoding.ASCII.GetBytes(BuildReply(frame));
                    byte[] response = new byte[6 + reply.Length];
                    header.AsSpan(0, 4).CopyTo(response);
                    if (CorruptTransactionId)
                    {
                        response[0] = unchecked((byte)(response[0] + 1));
                    }

                    BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(4, 2), (ushort)reply.Length);
                    reply.CopyTo(response, 6);
                    await stream.WriteAsync(response.AsMemory(), token);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or SocketException or ObjectDisposedException)
            {
                // The client closed the connection or the server is being stopped.
            }
        }
    }

    private string BuildReply(string frame)
    {
        string unit = frame.Substring(1, 2);
        string code = frame.Substring(3, 2);
        string full = frame[3..^2];

        string data;
        if (full.StartsWith("ID", StringComparison.Ordinal))
        {
            data = IdentityData;
        }
        else if (full.StartsWith("RC", StringComparison.Ordinal))
        {
            data = ClockData;
        }
        else
        {
            string parameters = full[(full.StartsWith("RN", StringComparison.Ordinal) ? 3 : 2)..];
            int address = int.Parse(parameters.AsSpan(0, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            int count = int.Parse(parameters.AsSpan(4, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            data = BuildData(full, address, count);
        }

        return PcomAsciiCodec.BuildResponse(
            int.Parse(unit, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture),
            code,
            data);
    }

    private string BuildData(string full, int address, int count)
    {
        var text = new StringBuilder();
        for (int i = 0; i < count; i++)
        {
            int index = address + i;
            if (full.StartsWith("RB", StringComparison.Ordinal))
            {
                text.Append(Bits.GetValueOrDefault(index) ? '1' : '0');
            }
            else if (full.StartsWith("RW", StringComparison.Ordinal))
            {
                text.Append(Words.GetValueOrDefault(index).ToString("X4", CultureInfo.InvariantCulture));
            }
            else if (full.StartsWith("RNF", StringComparison.Ordinal))
            {
                uint bits = Floats.GetValueOrDefault(index);
                uint swapped = (bits << 16) | (bits >> 16);
                text.Append(swapped.ToString("X8", CultureInfo.InvariantCulture));
            }
            else
            {
                text.Append(DWords.GetValueOrDefault(index).ToString("X8", CultureInfo.InvariantCulture));
            }
        }

        return text.ToString();
    }
}
