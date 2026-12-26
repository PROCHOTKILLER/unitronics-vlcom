using System.Globalization;
using Vlcom.Core.Operands;
using Vlcom.Core.Resources;
using Vlcom.Core.Transport;

namespace Vlcom.Core.Ascii;

/// <summary>
/// PCOM ASCII read command client. Stage E0 contains no writes (SB/SW/SNL...) and no control commands (CCR/CCS/CCE/CCI).
/// </summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] All reads are sent as idempotent, so the transport may retry them after a communication
/// error. Long reads are split into requests that fit within <see cref="ReadLimits"/>.
/// </remarks>
public sealed class PcomAsciiClient
{
    private readonly IPcomTransport _transport;

    /// <summary>Creates a client for a single controller.</summary>
    /// <param name="transport">Transport (the client does not take ownership of it).</param>
    /// <param name="unitId">Controller Unit ID (0-255).</param>
    public PcomAsciiClient(IPcomTransport transport, int unitId)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentOutOfRangeException.ThrowIfNegative(unitId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(unitId, 255);

        _transport = transport;
        UnitId = unitId;
    }

    /// <summary>Controller Unit ID.</summary>
    public int UnitId { get; }

    /// <summary>Sends the <c>ID</c> command and interprets the response.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<PcomIdentity> IdentifyAsync(CancellationToken cancellationToken = default)
    {
        string data = await SendAsync(PcomAsciiCodec.BuildRequest(UnitId, "ID", string.Empty), "ID", cancellationToken)
            .ConfigureAwait(false);
        return PcomIdentityParser.Parse(data);
    }

    /// <summary>Reads the controller clock (<c>RC</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<PcomClockReading> ReadClockAsync(CancellationToken cancellationToken = default)
    {
        string data = await SendAsync(PcomAsciiCodec.BuildRequest(UnitId, "RC", string.Empty), "RC", cancellationToken)
            .ConfigureAwait(false);
        return PcomClockDecoder.Decode(data);
    }

    /// <summary>Reads bits (a type of width <see cref="OperandWidth.Bit"/>).</summary>
    /// <param name="type">Operand type.</param>
    /// <param name="address">Start address.</param>
    /// <param name="count">Number of bits.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IReadOnlyList<bool>> ReadBitsAsync(OperandType type, int address, int count, CancellationToken cancellationToken = default)
    {
        List<uint> patterns = await ReadPatternsAsync(CreateAddress(type, address, count, OperandWidth.Bit), cancellationToken)
            .ConfigureAwait(false);
        return patterns.Select(pattern => pattern != 0).ToArray();
    }

    /// <summary>Reads 16-bit values as raw unsigned words.</summary>
    /// <param name="type">Operand type of 16-bit width.</param>
    /// <param name="address">Start address.</param>
    /// <param name="count">Number of values.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IReadOnlyList<ushort>> ReadWordsAsync(OperandType type, int address, int count, CancellationToken cancellationToken = default)
    {
        List<uint> patterns = await ReadPatternsAsync(CreateAddress(type, address, count, OperandWidth.Word16), cancellationToken)
            .ConfigureAwait(false);
        return patterns.Select(pattern => (ushort)pattern).ToArray();
    }

    /// <summary>Reads 32-bit values as raw unsigned double words (after word swapping, if the type requires it).</summary>
    /// <param name="type">Operand type of 32-bit width.</param>
    /// <param name="address">Start address.</param>
    /// <param name="count">Number of values.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IReadOnlyList<uint>> ReadDWordsAsync(OperandType type, int address, int count, CancellationToken cancellationToken = default)
    {
        List<uint> patterns = await ReadPatternsAsync(CreateAddress(type, address, count, OperandWidth.DWord32), cancellationToken)
            .ConfigureAwait(false);
        return patterns;
    }

    /// <summary>Reads floating-point numbers (<see cref="OperandType.MF"/>).</summary>
    /// <param name="address">Start address.</param>
    /// <param name="count">Number of values.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IReadOnlyList<float>> ReadFloatsAsync(int address, int count, CancellationToken cancellationToken = default)
    {
        List<uint> patterns = await ReadPatternsAsync(CreateAddress(OperandType.MF, address, count, OperandWidth.DWord32), cancellationToken)
            .ConfigureAwait(false);
        return patterns.Select(PcomAsciiCodec.DecodeFloat).ToArray();
    }

    /// <summary>Reads an operand range and returns the values with their raw representation.</summary>
    /// <param name="address">Operand or range address.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IReadOnlyList<OperandValue>> ReadAsync(OperandAddress address, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(address);

        OperandTypeInfo info = address.Info;
        List<uint> patterns = await ReadPatternsAsync(address, cancellationToken).ConfigureAwait(false);

        var values = new List<OperandValue>(patterns.Count);
        for (int i = 0; i < patterns.Count; i++)
        {
            values.Add(ToValue(info, address.Start + i, patterns[i]));
        }

        return values;
    }

    private static OperandAddress CreateAddress(OperandType type, int address, int count, OperandWidth expectedWidth)
    {
        OperandTypeInfo info = OperandCatalog.Get(type);
        if (info.Width != expectedWidth)
        {
            throw new ArgumentException(
                string.Format(CultureInfo.InvariantCulture, CoreText.Client_WidthMismatch, info.Mnemonic, info.Width, expectedWidth),
                nameof(type));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(address);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((long)address + count - 1, OperandAddress.MaxAddress);
        return new OperandAddress(type, address, count);
    }

    private static OperandValue ToValue(OperandTypeInfo info, int index, uint pattern)
    {
        switch (info.Width)
        {
            case OperandWidth.Bit:
                return new OperandValue(info, index, pattern != 0, pattern != 0 ? "1" : "0");

            case OperandWidth.Word16:
                {
                    ushort word = (ushort)pattern;
                    long number = info.IsSigned ? (long)(short)word : (long)word;
                    return new OperandValue(info, index, number, word.ToString("X4", CultureInfo.InvariantCulture));
                }

            default:
                {
                    string raw = pattern.ToString("X8", CultureInfo.InvariantCulture);
                    if (info.IsFloat)
                    {
                        return new OperandValue(info, index, PcomAsciiCodec.DecodeFloat(pattern), raw);
                    }

                    long number = info.IsSigned ? (long)(int)pattern : (long)pattern;
                    return new OperandValue(info, index, number, raw);
                }
        }
    }

    private async Task<List<uint>> ReadPatternsAsync(OperandAddress address, CancellationToken cancellationToken)
    {
        OperandTypeInfo info = address.Info;
        var patterns = new List<uint>(address.Count);

        foreach (PlannedRead planned in PcomReadPlanner.Plan(UnitId, address))
        {
            string data = await SendAsync(planned.Frame, planned.Code, cancellationToken).ConfigureAwait(false);
            int count = planned.Chunk.Count;
            switch (info.Width)
            {
                case OperandWidth.Bit:
                    foreach (bool bit in PcomAsciiCodec.DecodeBits(data, count))
                    {
                        patterns.Add(bit ? 1u : 0u);
                    }

                    break;

                case OperandWidth.Word16:
                    foreach (ushort word in PcomAsciiCodec.DecodeWords(data, count))
                    {
                        patterns.Add(word);
                    }

                    break;

                default:
                    patterns.AddRange(PcomAsciiCodec.DecodeDWords(data, count, info.WordSwapped));
                    break;
            }
        }

        return patterns;
    }

    private async Task<string> SendAsync(string frame, string code, CancellationToken cancellationToken)
    {
        string reply = await _transport.SendAsciiAsync(frame, isIdempotent: true, cancellationToken).ConfigureAwait(false);
        return PcomAsciiCodec.ParseResponse(reply, UnitId, code);
    }
}
