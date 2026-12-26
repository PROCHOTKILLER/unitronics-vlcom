using System.Globalization;

namespace Vlcom.Core.Ascii;

/// <summary>Controller clock reading (the <c>RC</c> command).</summary>
/// <param name="Timestamp">Controller local time (<see cref="DateTimeKind.Unspecified"/>).</param>
/// <param name="DayOfWeekCode">Day of week per the controller (1 = Sunday).</param>
/// <param name="Raw">Raw 14 hex digits of the response.</param>
public sealed record PcomClockReading(DateTime Timestamp, int DayOfWeekCode, string Raw);

/// <summary>Decoder for the <c>RC</c> response.</summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Seven fields (second, minute, hour, day of week, day, month, 2-digit year) stored
/// in decimal on hex digits (BCD). The encoding is confirmed by a Vision controller response (e.g. <c>28080001291126</c>
/// = 11/29/2026 00:08:28, Sunday). The year is interpreted as 2000 + YY.
/// </remarks>
public static class PcomClockDecoder
{
    private const int FieldCount = 7;

    /// <summary>Decodes the 14 hex digits of the <c>RC</c> response.</summary>
    /// <param name="data">Response data.</param>
    /// <exception cref="PcomProtocolException">The data has a bad format or values out of range.</exception>
    public static PcomClockReading Decode(string data)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Length != FieldCount * 2)
        {
            throw new PcomProtocolException(
                PcomProtocolErrorKind.BadData,
                $"Odpowiedź zegara ma {data.Length.ToString(CultureInfo.InvariantCulture)} znaków, oczekiwano {(FieldCount * 2).ToString(CultureInfo.InvariantCulture)}.");
        }

        var fields = new int[FieldCount];
        for (int i = 0; i < FieldCount; i++)
        {
            if (!int.TryParse(data.AsSpan(i * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int raw)
                || !PcomAsciiCodec.TryDecodeBcd(raw, out fields[i]))
            {
                throw new PcomProtocolException(
                    PcomProtocolErrorKind.BadData,
                    $"Pole zegara {(i + 1).ToString(CultureInfo.InvariantCulture)} ('{data.Substring(i * 2, 2)}') nie jest poprawnym zapisem BCD.");
            }
        }

        int second = fields[0];
        int minute = fields[1];
        int hour = fields[2];
        int dayOfWeek = fields[3];
        int day = fields[4];
        int month = fields[5];
        int year = 2000 + fields[6];

        // [ERROR HANDLING AND EDGE CASES]
        // Ranges are checked explicitly so that an invalid clock yields PcomProtocolException instead of ArgumentOutOfRangeException.
        bool valid = second <= 59 && minute <= 59 && hour <= 23
            && dayOfWeek is >= 1 and <= 7
            && month is >= 1 and <= 12
            && day >= 1 && day <= DateTime.DaysInMonth(year, month);
        if (!valid)
        {
            throw new PcomProtocolException(PcomProtocolErrorKind.BadData, $"Odpowiedź zegara '{data}' zawiera wartości poza zakresem.");
        }

        var timestamp = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
        return new PcomClockReading(timestamp, dayOfWeek, data);
    }
}
