using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Polyfills;
using Vlcom.Core.Transport;

namespace Vlcom.Tests;

/// <summary>Parts written for .NET Framework 4.8: they must behave like the originals of .NET 10.</summary>
public sealed class CompatibilityLayerTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task NetworkRead_WithoutData_EndsWhenCancelled()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            using TcpClient client = await TcpConnector.ConnectAsync("127.0.0.1", PortOf(listener), CancellationToken.None);
            using TcpClient server = await listener.AcceptTcpClientAsync();
            using var stream = new CancellableNetworkStream(client.GetStream());
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

            Task<int> read = stream.ReadAsync(new byte[16], 0, 16, cancellation.Token);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read.WaitAsync(Limit));
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Accept_WithoutClient_EndsWhenCancelled()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        Task<TcpClient> accept = listener.AcceptTcpClientAsync(cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => accept.WaitAsync(Limit));
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("localhost")]
    public async Task Connect_ReachesIPv6Listener(string host)
    {
        var listener = new TcpListener(IPAddress.IPv6Loopback, 0);
        listener.Start();
        try
        {
            using TcpClient client = await TcpConnector.ConnectAsync(host, PortOf(listener), CancellationToken.None);

            Assert.True(client.Connected);
            Assert.True(client.NoDelay);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Connect_ReachesIPv4Listener_ByHostName()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            using TcpClient client = await TcpConnector.ConnectAsync("localhost", PortOf(listener), CancellationToken.None);

            Assert.True(client.Connected);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Connect_WithCancelledToken_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => TcpConnector.ConnectAsync("127.0.0.1", 1, cancellation.Token));
    }

    // Expected texts: float.ToString(CultureInfo.InvariantCulture) of .NET 10.
    [Theory]
    [InlineData(0f, "0")]
    [InlineData(-0f, "-0")]
    [InlineData(12.3f, "12.3")]
    [InlineData(-0.1f, "-0.1")]
    [InlineData(12345.67f, "12345.67")]
    [InlineData(1f / 3f, "0.33333334")]
    [InlineData(100f, "100")]
    [InlineData(1234567f, "1234567")]
    [InlineData(16777216f, "16777216")]
    [InlineData(1364332.25f, "1364332.2")]
    [InlineData(1e8f, "100000000")]
    [InlineData(1e9f, "1E+09")]
    [InlineData(1.5e-4f, "0.00015")]
    [InlineData(1.5e-5f, "1.5E-05")]
    [InlineData(float.NaN, "NaN")]
    [InlineData(float.NegativeInfinity, "-Infinity")]
    [InlineData(float.MaxValue, "3.4028235E+38")]
    [InlineData(float.Epsilon, "1E-45")]
    public void RoundTripText_HasFewestDigitsThatKeepTheValue(float value, string expected)
    {
        string text = RoundTripText.Format(value);

        Assert.Equal(expected, text);
        Assert.Equal(value, float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void RoundTripText_KeepsEveryBitPattern()
    {
        var random = new Random(20261226);
        for (int i = 0; i < 50_000; i++)
        {
            uint bits = unchecked((uint)random.Next(int.MinValue, int.MaxValue));
            float value = BitConverter.UInt32BitsToSingle(bits);
            if (!float.IsFinite(value))
            {
                continue;
            }

            float parsed = float.Parse(RoundTripText.Format(value), NumberStyles.Float, CultureInfo.InvariantCulture);

            Assert.Equal(bits, BitConverter.SingleToUInt32Bits(parsed));
        }
    }

    private static int PortOf(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;
}
