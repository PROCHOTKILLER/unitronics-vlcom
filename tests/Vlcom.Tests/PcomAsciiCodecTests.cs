using Vlcom.Core.Ascii;

namespace Vlcom.Tests;

public sealed class PcomAsciiCodecTests
{
    [Fact]
    public void BuildRequest_ReadWords_MatchesDocumentedVector()
    {
        string frame = PcomAsciiCodec.BuildRequest(1, "RE", "002005");

        Assert.Equal("/01RE0020051F\r", frame);
    }

    [Fact]
    public void Checksum_SumsAsciiCodesModulo256()
    {
        Assert.Equal("1F", PcomAsciiCodec.Checksum("01RE002005"));
    }

    [Fact]
    public void BuildReadParameters_FormatsAddressAndLengthAsHex()
    {
        Assert.Equal("00FF0A", PcomAsciiCodec.BuildReadParameters(255, 10));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(0, 256)]
    [InlineData(65536, 1)]
    public void BuildReadParameters_RejectsOutOfRange(int address, int count)
    {
        Assert.ThrowsAny<ArgumentOutOfRangeException>(() => PcomAsciiCodec.BuildReadParameters(address, count));
    }

    [Fact]
    public void ParseResponse_ValidFrame_ReturnsData()
    {
        string data = PcomAsciiCodec.ParseResponse(Reply("00", "RW", "00010002"), 0, "RW");

        Assert.Equal("00010002", data);
    }

    [Fact]
    public void ParseResponse_EchoesTwoCharactersOfLongCode()
    {
        string data = PcomAsciiCodec.ParseResponse(Reply("00", "RN", "00000001"), 0, "RNL");

        Assert.Equal("00000001", data);
    }

    [Fact]
    public void ParseResponse_BadChecksum_Throws()
    {
        string frame = Reply("00", "RW", "0001")[..^3] + "00\r";

        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.ParseResponse(frame, 0, "RW"));

        Assert.Equal(PcomProtocolErrorKind.BadChecksum, ex.Kind);
    }

    [Fact]
    public void ParseResponse_WrongUnitId_Throws()
    {
        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.ParseResponse(Reply("05", "RW", "0001"), 0, "RW"));

        Assert.Equal(PcomProtocolErrorKind.UnitIdMismatch, ex.Kind);
    }

    [Fact]
    public void ParseResponse_WrongEcho_Throws()
    {
        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.ParseResponse(Reply("00", "RB", "0001"), 0, "RW"));

        Assert.Equal(PcomProtocolErrorKind.CommandMismatch, ex.Kind);
    }

    [Fact]
    public void ParseResponse_TooShort_Throws()
    {
        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.ParseResponse("/A00", 0, "RW"));

        Assert.Equal(PcomProtocolErrorKind.FrameTooShort, ex.Kind);
    }

    [Fact]
    public void ParseResponse_ErrorFrame_ThrowsDeviceError()
    {
        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.ParseResponse("/E00ER0000\r", 0, "RW"));

        Assert.Equal(PcomProtocolErrorKind.DeviceError, ex.Kind);
    }

    [Fact]
    public void ParseResponse_MissingSlash_Throws()
    {
        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.ParseResponse("XA00RW0001AA", 0, "RW"));

        Assert.Equal(PcomProtocolErrorKind.BadFrameStart, ex.Kind);
    }

    [Fact]
    public void DecodeWords_ParsesHex()
    {
        Assert.Equal(new ushort[] { 1, 0xFFFF }, PcomAsciiCodec.DecodeWords("0001FFFF", 2));
    }

    [Fact]
    public void DecodeWords_WrongLength_Throws()
    {
        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.DecodeWords("0001", 2));

        Assert.Equal(PcomProtocolErrorKind.BadData, ex.Kind);
    }

    [Fact]
    public void DecodeBits_RejectsInvalidCharacter()
    {
        Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.DecodeBits("10X", 3));
    }

    [Fact]
    public void DecodeDWords_WordSwap_ReordersHalves()
    {
        Assert.Equal(0x4640E6AEu, PcomAsciiCodec.DecodeDWords("E6AE4640", 1, wordSwapped: true)[0]);
        Assert.Equal(0xE6AE4640u, PcomAsciiCodec.DecodeDWords("E6AE4640", 1, wordSwapped: false)[0]);
    }

    [Fact]
    public void DecodeFloat_SwappedWire_Gives12345_67()
    {
        uint bits = PcomAsciiCodec.DecodeDWords("E6AE4640", 1, wordSwapped: true)[0];

        Assert.InRange(PcomAsciiCodec.DecodeFloat(bits), 12345.66f, 12345.68f);
    }

    [Theory]
    [InlineData(0x59, 59, true)]
    [InlineData(0x00, 0, true)]
    [InlineData(0x1A, 20, false)]
    public void TryDecodeBcd_ChecksDigits(int value, int expected, bool valid)
    {
        bool result = PcomAsciiCodec.TryDecodeBcd(value, out int decoded);

        Assert.Equal(valid, result);
        if (valid)
        {
            Assert.Equal(expected, decoded);
        }
    }

    [Fact]
    public void Escape_ShowsCarriageReturn()
    {
        Assert.Equal("/01RE0020051F\\r", PcomAsciiCodec.Escape("/01RE0020051F\r"));
    }

    [Fact]
    public void ClockDecoder_DecodesDocumentedExample()
    {
        PcomClockReading reading = PcomClockDecoder.Decode("00301501290401");

        Assert.Equal(new DateTime(2001, 4, 29, 15, 30, 0, DateTimeKind.Unspecified), reading.Timestamp);
        Assert.Equal(1, reading.DayOfWeekCode);
    }

    [Fact]
    public void ClockDecoder_InvalidMonth_Throws()
    {
        Assert.Throws<PcomProtocolException>(() => PcomClockDecoder.Decode("00301501291301"));
    }

    [Fact]
    public void IdentityParser_KnownModel_ReturnsNameAndFirmware()
    {
        PcomIdentity identity = PcomIdentityParser.Parse("49C3A00200100B");

        Assert.Equal("49C3", identity.ModelCode);
        Assert.Equal("V570-57-C30/V290-19-C30", identity.ModelName);
        Assert.Equal("A", identity.Revision);
        PcomFirmwareEntry entry = Assert.Single(identity.Firmware);
        Assert.Equal("O/S", entry.TypeName);
    }

    [Fact]
    public void IdentityParser_UnknownModel_ReturnsRawOnly()
    {
        PcomIdentity identity = PcomIdentityParser.Parse("ZZZZ0000");

        Assert.Null(identity.ModelCode);
        Assert.Equal("ZZZZ0000", identity.Raw);
        Assert.Empty(identity.Firmware);
    }

    [Fact]
    public void ParseResponse_ChecksumExcludesStx1_HandComputedVector()
    {
        // [ALGORITHM AND MATH] "00RW0001": 48+48+82+87+48+48+48+49 = 458; 458 mod 256 = 0xCA.
        Assert.Equal("0001", PcomAsciiCodec.ParseResponse("/A00RW0001CA\r", 0, "RW"));
    }

    [Fact]
    public void ParseResponse_ChecksumIncludingLetterA_IsRejected()
    {
        // [ALGORITHM AND MATH] Checksum computed including 'A': 458 + 65 = 523; mod 256 = 0x0B.
        var ex = Assert.Throws<PcomProtocolException>(() => PcomAsciiCodec.ParseResponse("/A00RW00010B\r", 0, "RW"));

        Assert.Equal(PcomProtocolErrorKind.BadChecksum, ex.Kind);
    }

    [Fact]
    public void BuildResponse_MatchesHandComputedVector()
    {
        Assert.Equal("/A00RW0001CA\r", PcomAsciiCodec.BuildResponse(0, "RW", "0001"));
    }

    [Fact]
    public void ClockDecoder_DecodesHardwareSample()
    {
        // [INTENT AND RATIONALE] RC sample from a Vision controller: 00:08:28, Sunday (01), 11/29/2026.
        PcomClockReading reading = PcomClockDecoder.Decode("28080001291126");

        Assert.Equal(new DateTime(2026, 11, 29, 0, 8, 28, DateTimeKind.Unspecified), reading.Timestamp);
        Assert.Equal(1, reading.DayOfWeekCode);
    }

    private static string Reply(string unit, string echo, string data) =>
        PcomAsciiCodec.BuildResponse(int.Parse(unit, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture), echo, data);
}
