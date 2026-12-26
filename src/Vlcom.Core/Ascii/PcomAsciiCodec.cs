using System.Globalization;

namespace Vlcom.Core.Ascii;

/// <summary>PCOM ASCII frame codec: request building, checksum, response parsing.</summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Request: <c>/</c> + Unit ID (2 hex) + code + parameters + checksum (2 hex, uppercase) + CR.
/// Response: <c>/A</c> + Unit ID + 2 code characters + data + checksum + CR. The checksum is the sum of ASCII codes modulo 256
/// computed without the frame start marker (STX): without <c>/</c> in a request, without <c>/A</c> in a response (STX1 in the documentation).
/// </remarks>
public static class PcomAsciiCodec
{
    /// <summary>Frame end character.</summary>
    public const char FrameEnd = '\r';

    /// <summary>Smallest valid response: <c>/</c>, status, Unit ID (2), code (2), checksum (2) = 8 characters.</summary>
    private const int MinimumResponseLength = 8;

    /// <summary>Computes the checksum: sum of ASCII codes modulo 256 as 2 uppercase hex digits.</summary>
    /// <param name="text">Characters covered by the checksum (without the leading <c>/</c> and without the checksum itself).</param>
    public static string Checksum(ReadOnlySpan<char> text)
    {
        int sum = 0;
        foreach (char c in text)
        {
            sum += c;
        }

        return (sum & 0xFF).ToString("X2", CultureInfo.InvariantCulture);
    }

    /// <summary>Builds a request frame including the trailing CR.</summary>
    /// <param name="unitId">Controller Unit ID (0-255).</param>
    /// <param name="code">Command code (2 or 3 characters, e.g. <c>RE</c>, <c>RNL</c>).</param>
    /// <param name="parameters">Command parameters (may be empty).</param>
    public static string BuildRequest(int unitId, string code, string parameters)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(unitId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(unitId, 255);
        ArgumentException.ThrowIfNullOrEmpty(code);
        ArgumentNullException.ThrowIfNull(parameters);

        string body = unitId.ToString("X2", CultureInfo.InvariantCulture) + code + parameters;
        return "/" + body + Checksum(body) + FrameEnd;
    }

    /// <summary>Builds a response frame (<c>/A</c> + Unit ID + echo + data + checksum + CR); used by server fakes in tests.</summary>
    /// <param name="unitId">Controller Unit ID (0-255).</param>
    /// <param name="echo">Command code in the response (2 characters).</param>
    /// <param name="data">Response data (may be empty).</param>
    public static string BuildResponse(int unitId, string echo, string data)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(unitId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(unitId, 255);
        ArgumentException.ThrowIfNullOrEmpty(echo);
        ArgumentNullException.ThrowIfNull(data);

        string body = unitId.ToString("X2", CultureInfo.InvariantCulture) + echo + data;
        return "/A" + body + Checksum(body) + FrameEnd;
    }

    /// <summary>Builds read parameters: address (4 hex) and length (2 hex).</summary>
    /// <param name="address">Start address (0-65535).</param>
    /// <param name="count">Number of elements (1-255).</param>
    public static string BuildReadParameters(int address, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(address);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(address, 0xFFFF);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 0xFF);

        return address.ToString("X4", CultureInfo.InvariantCulture) + count.ToString("X2", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Validates a response and returns its data (between the command code and the checksum).
    /// </summary>
    /// <param name="frame">Response frame with or without the trailing CR.</param>
    /// <param name="expectedUnitId">Unit ID from the request.</param>
    /// <param name="requestCode">Command code from the request; only the first 2 characters are compared.</param>
    /// <exception cref="PcomProtocolException">The frame is invalid.</exception>
    public static string ParseResponse(string frame, int expectedUnitId, string requestCode)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentException.ThrowIfNullOrEmpty(requestCode);

        string text = frame.TrimEnd('\r', '\n');

        // [ERROR HANDLING AND EDGE CASES]
        // Check order: length, start character, error frame, status 'A', checksum, Unit ID, code echo. The error frame is
        // recognized before the checksum because its format and checksum range are neither documented nor confirmed on a controller.
        if (text.Length < MinimumResponseLength)
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.FrameTooShort,
                $"Odpowiedź ma {text.Length.ToString(CultureInfo.InvariantCulture)} znaków, minimum to {MinimumResponseLength.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (text[0] != '/')
        {
            throw new PcomProtocolException(PcomProtocolErrorKind.BadFrameStart, "Odpowiedź nie zaczyna się od znaku '/'.");
        }

        if (text[1] == 'E')
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.DeviceError,
                $"Sterownik zwrócił ramkę błędu (kod {text.Substring(4, 2)}); format ramki błędu jest niepotwierdzony na sterowniku.");
        }

        if (text[1] != 'A')
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.UnexpectedStatus,
                $"Nieoczekiwany znak statusu odpowiedzi '{text[1]}' (oczekiwano 'A').");
        }

        // [ARCHITECTURE AND ADR] Checksum without STX1 ('/A'): the documentation computes the checksum without the frame start marker.
        string body = text[2..^2];
        string expectedChecksum = Checksum(body);
        string actualChecksum = text[^2..];
        if (!string.Equals(expectedChecksum, actualChecksum, StringComparison.OrdinalIgnoreCase))
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.BadChecksum,
                $"Zła suma kontrolna odpowiedzi: otrzymano {actualChecksum}, obliczono {expectedChecksum}.");
        }

        if (!int.TryParse(text.AsSpan(2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int unitId)
            || unitId != expectedUnitId)
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.UnitIdMismatch,
                $"UnitID w odpowiedzi ({text.Substring(2, 2)}) różni się od oczekiwanego ({expectedUnitId.ToString("X2", CultureInfo.InvariantCulture)}).");
        }

        // The response repeats only the first 2 characters of the request code (RNL -> RN).
        ReadOnlySpan<char> echo = text.AsSpan(4, 2);
        ReadOnlySpan<char> expectedEcho = requestCode.AsSpan(0, Math.Min(2, requestCode.Length));
        if (!echo.SequenceEqual(expectedEcho))
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.CommandMismatch,
                $"Kod polecenia w odpowiedzi ({echo.ToString()}) różni się od oczekiwanego ({expectedEcho.ToString()}).");
        }

        return text[6..^2];
    }

    /// <summary>Decodes a bit string (<c>0</c>/<c>1</c>, one character per bit).</summary>
    /// <param name="data">Response data.</param>
    /// <param name="count">Expected number of bits.</param>
    public static bool[] DecodeBits(string data, int count)
    {
        ArgumentNullException.ThrowIfNull(data);
        EnsureLength(data, count, 1);

        var bits = new bool[count];
        for (int i = 0; i < count; i++)
        {
            bits[i] = data[i] switch
            {
                '0' => false,
                '1' => true,
                _ => throw new PcomProtocolException(
                    PcomProtocolErrorKind.BadData,
                    $"Niepoprawny znak bitu '{data[i]}' na pozycji {i.ToString(CultureInfo.InvariantCulture)}."),
            };
        }

        return bits;
    }

    /// <summary>Decodes 16-bit values (4 hex digits each).</summary>
    /// <param name="data">Response data.</param>
    /// <param name="count">Expected number of values.</param>
    public static ushort[] DecodeWords(string data, int count)
    {
        ArgumentNullException.ThrowIfNull(data);
        EnsureLength(data, count, 4);

        var values = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = (ushort)ParseHex(data.AsSpan(i * 4, 4));
        }

        return values;
    }

    /// <summary>Decodes 32-bit values (8 hex digits each), optionally with 16-bit word swapping.</summary>
    /// <param name="data">Response data.</param>
    /// <param name="count">Expected number of values.</param>
    /// <param name="wordSwapped">Whether the low word precedes the high word on the wire.</param>
    public static uint[] DecodeDWords(string data, int count, bool wordSwapped)
    {
        ArgumentNullException.ThrowIfNull(data);
        EnsureLength(data, count, 8);

        var values = new uint[count];
        for (int i = 0; i < count; i++)
        {
            uint first = ParseHex(data.AsSpan(i * 8, 4));
            uint second = ParseHex(data.AsSpan((i * 8) + 4, 4));
            values[i] = wordSwapped ? (second << 16) | first : (first << 16) | second;
        }

        return values;
    }

    /// <summary>Decodes a floating-point number from an IEEE 754 bit pattern.</summary>
    /// <param name="bits">Bit pattern after word swapping.</param>
    public static float DecodeFloat(uint bits) => BitConverter.UInt32BitsToSingle(bits);

    /// <summary>Decodes a BCD byte (two decimal digits in one byte) to a number.</summary>
    /// <param name="value">Byte value.</param>
    /// <param name="decoded">Number 0-99.</param>
    public static bool TryDecodeBcd(int value, out int decoded)
    {
        int high = value >> 4;
        int low = value & 0x0F;
        decoded = (high * 10) + low;
        return high <= 9 && low <= 9;
    }

    private static void EnsureLength(string data, int count, int widthChars)
    {
        int expected = count * widthChars;
        if (data.Length != expected)
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.BadData,
                $"Dane odpowiedzi mają {data.Length.ToString(CultureInfo.InvariantCulture)} znaków, oczekiwano {expected.ToString(CultureInfo.InvariantCulture)}.");
        }
    }

    private static uint ParseHex(ReadOnlySpan<char> digits)
    {
        if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
        {
            throw new PcomProtocolException(PcomProtocolErrorKind.BadData, $"Niepoprawne cyfry szesnastkowe '{digits.ToString()}'.");
        }

        return value;
    }

    /// <summary>Converts a frame to a displayable form (CR as <c>\r</c>).</summary>
    /// <param name="frame">The frame.</param>
    public static string Escape(string frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return frame
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }
}
