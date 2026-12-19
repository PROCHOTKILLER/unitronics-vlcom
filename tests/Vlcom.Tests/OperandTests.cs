using Vlcom.Core.Ascii;
using Vlcom.Core.Operands;

namespace Vlcom.Tests;

public sealed class OperandTests
{
    [Theory]
    [InlineData("MI10", OperandType.MI, 10, 1)]
    [InlineData("mi 10", OperandType.MI, 10, 1)]
    [InlineData("MI10..19", OperandType.MI, 10, 10)]
    [InlineData("MI10:10", OperandType.MI, 10, 10)]
    [InlineData("MB0..15", OperandType.MB, 0, 16)]
    [InlineData("MF2", OperandType.MF, 2, 1)]
    [InlineData("T5", OperandType.TimerBit, 5, 1)]
    [InlineData("T5.Current", OperandType.TimerCurrent, 5, 1)]
    [InlineData("C3.Preset", OperandType.CounterPreset, 3, 1)]
    [InlineData("MI65535", OperandType.MI, 65535, 1)]
    public void Parse_ValidForms(string text, OperandType type, int start, int count)
    {
        OperandAddress address = OperandAddress.Parse(text);

        Assert.Equal(type, address.Type);
        Assert.Equal(start, address.Start);
        Assert.Equal(count, address.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("MI")]
    [InlineData("10")]
    [InlineData("XX5")]
    [InlineData("MI10..5")]
    [InlineData("MI10:0")]
    [InlineData("MI65536")]
    [InlineData("MI65535:2")]
    [InlineData("MI5.Current")]
    [InlineData("T5.Bogus")]
    public void Parse_InvalidForms_Throw(string text)
    {
        var ex = Assert.Throws<OperandAddressException>(() => OperandAddress.Parse(text));

        Assert.Equal("ADDRESS_INVALID", ex.Code);
    }

    [Fact]
    public void Display_FormatsRangesAndSuffixes()
    {
        Assert.Equal("MI10..14", OperandAddress.Parse("MI10:5").Display);
        Assert.Equal("T5.Current", OperandAddress.Parse("T5.Current").Display);
    }

    [Fact]
    public void Catalog_HasUniqueTypesAndAsciiCodes()
    {
        Assert.Equal(OperandCatalog.All.Count, OperandCatalog.All.Select(info => info.Type).Distinct().Count());
        Assert.Equal(OperandCatalog.All.Count, OperandCatalog.All.Select(info => info.AsciiReadCode).Distinct().Count());
    }

    [Fact]
    public void Catalog_OnlyFloatIsWordSwapped()
    {
        OperandType swapped = Assert.Single(OperandCatalog.All.Where(info => info.WordSwapped)).Type;

        Assert.Equal(OperandType.MF, swapped);
    }

    [Theory]
    [InlineData(10, 128, 1)]
    [InlineData(0, 128, 1)]
    [InlineData(0, 129, 2)]
    [InlineData(0, 300, 3)]
    public void ReadChunker_SplitsToLimit(int address, int count, int expectedChunks)
    {
        IReadOnlyList<ReadChunk> chunks = ReadChunker.Split(address, count, 128);

        Assert.Equal(expectedChunks, chunks.Count);
        Assert.Equal(count, chunks.Sum(chunk => chunk.Count));
        Assert.Equal(address, chunks[0].Address);
        for (int i = 1; i < chunks.Count; i++)
        {
            Assert.Equal(chunks[i - 1].Address + chunks[i - 1].Count, chunks[i].Address);
        }
    }

    [Fact]
    public void ReadPlanner_BuildsFramesWithRightCodes()
    {
        IReadOnlyList<PlannedRead> plan = PcomReadPlanner.Plan(1, OperandAddress.Parse("MI32:5"));

        PlannedRead only = Assert.Single(plan);
        Assert.Equal("RW", only.Code);
        Assert.Equal(PcomAsciiCodec.BuildRequest(1, "RW", "002005"), only.Frame);
    }

    [Fact]
    public void ReadPlanner_LongRange_SplitsIntoSeveralFrames()
    {
        IReadOnlyList<PlannedRead> plan = PcomReadPlanner.Plan(0, OperandAddress.Parse("MI0:100"));

        Assert.Equal(2, plan.Count);
        Assert.Equal(ReadLimits.MaxWordsPerRequest, plan[0].Chunk.Count);
    }
}
