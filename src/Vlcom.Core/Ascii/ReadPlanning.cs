using Vlcom.Core.Operands;
using Vlcom.Core.Resources;

namespace Vlcom.Core.Ascii;

/// <summary>Limits on the number of elements in a single ASCII read request.</summary>
/// <remarks>
/// [WARNINGS AND CONSEQUENCES] The limits are conservative defaults so that the response fits in the controller's
/// frame; the manufacturer's documentation allows a length of up to 255. Confirm the actual limits on a controller.
/// </remarks>
public static class ReadLimits
{
    /// <summary>Maximum number of bits in a single request.</summary>
    public const int MaxBitsPerRequest = 128;

    /// <summary>Maximum number of 16-bit values in a single request.</summary>
    public const int MaxWordsPerRequest = 64;

    /// <summary>Maximum number of 32-bit values in a single request.</summary>
    public const int MaxDWordsPerRequest = 32;

    /// <summary>Returns the limit for an operand width.</summary>
    /// <param name="width">Operand width.</param>
    public static int For(OperandWidth width) => width switch
    {
        OperandWidth.Bit => MaxBitsPerRequest,
        OperandWidth.Word16 => MaxWordsPerRequest,
        OperandWidth.DWord32 => MaxDWordsPerRequest,
        _ => throw new ArgumentOutOfRangeException(nameof(width), width, CoreText.Operand_UnknownWidth),
    };
}

/// <summary>One part of a long read.</summary>
/// <param name="Address">Start address.</param>
/// <param name="Count">Number of elements.</param>
public readonly record struct ReadChunk(int Address, int Count);

/// <summary>Splits long reads into requests that fit within the limit.</summary>
public static class ReadChunker
{
    /// <summary>Splits a range into consecutive parts of at most <paramref name="maxPerChunk"/> elements.</summary>
    /// <param name="address">Start address.</param>
    /// <param name="count">Total number of elements (at least 1).</param>
    /// <param name="maxPerChunk">Element limit per part (at least 1).</param>
    public static IReadOnlyList<ReadChunk> Split(int address, int count, int maxPerChunk)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(address);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPerChunk, 1);

        var chunks = new List<ReadChunk>();
        int offset = 0;
        while (offset < count)
        {
            int size = Math.Min(maxPerChunk, count - offset);
            chunks.Add(new ReadChunk(address + offset, size));
            offset += size;
        }

        return chunks;
    }
}

/// <summary>A read request planned for sending.</summary>
/// <param name="Chunk">Address range.</param>
/// <param name="Code">ASCII command code.</param>
/// <param name="Frame">Complete request frame with the trailing CR.</param>
public sealed record PlannedRead(ReadChunk Chunk, string Code, string Frame);

/// <summary>Plans read frames without contacting the controller (the basis of <c>--dry-run</c> mode).</summary>
public static class PcomReadPlanner
{
    /// <summary>Builds the list of requests needed to read an address.</summary>
    /// <param name="unitId">Controller Unit ID.</param>
    /// <param name="address">Operand or range address.</param>
    public static IReadOnlyList<PlannedRead> Plan(int unitId, OperandAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        OperandTypeInfo info = address.Info;
        var plan = new List<PlannedRead>();
        foreach (ReadChunk chunk in ReadChunker.Split(address.Start, address.Count, ReadLimits.For(info.Width)))
        {
            string parameters = PcomAsciiCodec.BuildReadParameters(chunk.Address, chunk.Count);
            string frame = PcomAsciiCodec.BuildRequest(unitId, info.AsciiReadCode, parameters);
            plan.Add(new PlannedRead(chunk, info.AsciiReadCode, frame));
        }

        return plan;
    }
}
