using Vlcom.Core.Ascii;
using Vlcom.Core.Operands;
using Vlcom.Core.Transport;

namespace Vlcom.Tests;

public sealed class TcpClientEndToEndTests
{
    private static readonly PcomTransportOptions FastNoRetry = new(TimeSpan.FromMilliseconds(400), 0);

    [Fact]
    public async Task ReadWords_ReturnsSignedValues()
    {
        using var server = new FakePcomTcpServer();
        server.Words[10] = 0xFFFF;
        server.Words[11] = 42;
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        IReadOnlyList<OperandValue> values = await client.ReadAsync(OperandAddress.Parse("MI10:2"));

        Assert.Equal(-1L, values[0].Value);
        Assert.Equal("FFFF", values[0].Raw);
        Assert.Equal(42L, values[1].Value);
        Assert.Equal("MI11", values[1].Name);
    }

    [Fact]
    public async Task ReadBits_ReturnsBooleans()
    {
        using var server = new FakePcomTcpServer();
        server.Bits[1] = true;
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        IReadOnlyList<bool> bits = await client.ReadBitsAsync(OperandType.MB, 0, 3);

        Assert.Equal(new[] { false, true, false }, bits);
    }

    [Fact]
    public async Task ReadFloat_UsesWordSwap()
    {
        using var server = new FakePcomTcpServer();
        server.Floats[2] = BitConverter.SingleToUInt32Bits(12345.67f);
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        IReadOnlyList<float> values = await client.ReadFloatsAsync(2, 1);

        Assert.Equal(12345.67f, values[0]);
    }

    [Fact]
    public async Task ReadLongWord_IsSignedAndNotSwapped()
    {
        using var server = new FakePcomTcpServer();
        server.DWords[0] = 0xFFFFFFFE;
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        IReadOnlyList<OperandValue> values = await client.ReadAsync(OperandAddress.Parse("ML0"));

        Assert.Equal(-2L, values[0].Value);
    }

    [Fact]
    public async Task LongRange_IsSplitIntoSeveralRequests()
    {
        using var server = new FakePcomTcpServer();
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        IReadOnlyList<OperandValue> values = await client.ReadAsync(OperandAddress.Parse("MI0:100"));

        Assert.Equal(100, values.Count);
        Assert.Equal(2, server.Requests.Count);
    }

    [Fact]
    public async Task Identify_And_Clock_ParseReplies()
    {
        using var server = new FakePcomTcpServer(unitId: 1);
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 1);

        PcomIdentity identity = await client.IdentifyAsync();
        PcomClockReading clock = await client.ReadClockAsync();

        Assert.Equal("49C3", identity.ModelCode);
        Assert.Equal(new DateTime(2001, 4, 29, 15, 30, 0), clock.Timestamp);
    }

    [Fact]
    public async Task TransactionId_IncrementsWithEveryRequest()
    {
        using var server = new FakePcomTcpServer();
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        await client.ReadWordsAsync(OperandType.MI, 0, 1);
        await client.ReadWordsAsync(OperandType.MI, 0, 1);
        await client.ReadWordsAsync(OperandType.MI, 0, 1);

        Assert.Equal(new ushort[] { 1, 2, 3 }, server.TransactionIds.ToArray());
    }

    [Fact]
    public async Task SilentServer_CausesTimeoutError()
    {
        using var server = new FakePcomTcpServer { Silent = true };
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, new PcomTransportOptions(TimeSpan.FromMilliseconds(200), 0));
        var client = new PcomAsciiClient(transport, 0);

        var ex = await Assert.ThrowsAsync<PcomCommunicationException>(() => client.ReadWordsAsync(OperandType.MI, 0, 1));

        Assert.Equal(PcomCommunicationFailure.Timeout, ex.Failure);
        Assert.Equal("COMM_TIMEOUT", ex.IssueCode);
    }

    [Fact]
    public async Task ReplyWithDifferentTransactionId_IsRejected()
    {
        using var server = new FakePcomTcpServer { CorruptTransactionId = true };
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        var ex = await Assert.ThrowsAsync<PcomProtocolException>(() => client.ReadWordsAsync(OperandType.MI, 0, 1));

        Assert.Equal(PcomProtocolErrorKind.HeaderMismatch, ex.Kind);
    }

    [Fact]
    public async Task RefusedConnection_IsReportedAsCommunicationError()
    {
        int unusedPort;
        using (var probe = new FakePcomTcpServer())
        {
            unusedPort = probe.Port;
        }

        await using var transport = new TcpPcomTransport("127.0.0.1", unusedPort, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        await Assert.ThrowsAsync<PcomCommunicationException>(() => client.ReadWordsAsync(OperandType.MI, 0, 1));
    }

    [Fact]
    public async Task Client_NeverSendsWriteCodes()
    {
        using var server = new FakePcomTcpServer();
        await using var transport = new TcpPcomTransport("127.0.0.1", server.Port, FastNoRetry);
        var client = new PcomAsciiClient(transport, 0);

        await client.ReadAsync(OperandAddress.Parse("MB0:4"));
        await client.ReadAsync(OperandAddress.Parse("MI0:4"));
        await client.IdentifyAsync();

        Assert.All(server.Requests, frame => Assert.DoesNotMatch("^/..(S|CC|UG|US)", frame));
    }
}
