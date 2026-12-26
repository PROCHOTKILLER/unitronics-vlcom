using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using Vlcom.Core.Reporting;
using Vlcom.Core.Resources;

namespace Vlcom.Core.Operands;

/// <summary>Operand address syntax or range error (issue code <c>ADDRESS_INVALID</c>).</summary>
public sealed class OperandAddressException : Exception
{
    /// <summary>Creates the exception with a readable message.</summary>
    /// <param name="message">Error description.</param>
    public OperandAddressException(string message)
        : base(message)
    {
    }

    /// <summary>Issue code in the result envelope.</summary>
    /// <remarks>
    /// [INTENT AND RATIONALE] Instance property (not static) so callers handle it like <c>Code</c> on the other vlcom exceptions;
    /// an initialized auto-property also satisfies CA1822.
    /// </remarks>
    public string Code { get; } = ToolIssueCodes.AddressInvalid;
}

/// <summary>Operand address grammar.</summary>
internal static partial class OperandAddressGrammar
{
    private static readonly Regex AddressRegex = new(
        @"^\s*(?<prefix>[A-Za-z]+)\s*(?<start>[0-9]+)(?:\s*\.\.\s*(?<end>[0-9]+)|\s*:\s*(?<count>[0-9]+))?(?:\.(?<suffix>[A-Za-z]+))?\s*$",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// Prefix, start number, optionally a range <c>..end</c> or a count <c>:how-many</c>, optionally the <c>.Current</c> suffix.
    /// </summary>
    internal static Regex Address() => AddressRegex;
}

/// <summary>Address of a single operand or of a contiguous range of operands of the same type.</summary>
/// <param name="Type">Operand type.</param>
/// <param name="Start">Number of the first operand (0-65535).</param>
/// <param name="Count">Number of operands (at least 1).</param>
public sealed record OperandAddress(OperandType Type, int Start, int Count)
{
    /// <summary>Largest allowed operand number (16-bit address in a PCOM frame).</summary>
    public const int MaxAddress = 65535;

    /// <summary>Type metadata.</summary>
    public OperandTypeInfo Info => OperandCatalog.Get(Type);

    /// <summary>Number of the last operand in the range.</summary>
    public int End => Start + Count - 1;

    /// <summary>Human-readable form, e.g. <c>MI10..14</c>.</summary>
    public string Display => Count == 1
        ? Info.Format(Start)
        : Info.Format(Start) + ".." + End.ToString(CultureInfo.InvariantCulture);

    /// <summary>Parses an address; throws <see cref="OperandAddressException"/> on error.</summary>
    /// <param name="text">Text, e.g. <c>MI10</c>, <c>MI 10</c>, <c>MI10..19</c>, <c>MI10:10</c>, <c>T5.Current</c>.</param>
    public static OperandAddress Parse(string text)
    {
        if (TryParse(text, out OperandAddress? address, out string? error))
        {
            return address;
        }

        throw new OperandAddressException(error);
    }

    /// <summary>Attempts to parse an address.</summary>
    /// <param name="text">Address text.</param>
    /// <param name="address">Result on success.</param>
    /// <param name="error">Message on failure.</param>
    public static bool TryParse(
        string? text,
        [NotNullWhen(true)] out OperandAddress? address,
        [NotNullWhen(false)] out string? error)
    {
        address = null;
        error = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = CoreText.Address_Empty;
            return false;
        }

        Match match = OperandAddressGrammar.Address().Match(text);
        if (!match.Success)
        {
            error = TextFormat.Format(CoreText.Address_Invalid, text);
            return false;
        }

        string prefix = match.Groups["prefix"].Value.ToUpperInvariant();
        string suffix = match.Groups["suffix"].Success ? match.Groups["suffix"].Value : string.Empty;

        if (!OperandCatalog.TryFind(prefix, suffix, out OperandTypeInfo? info))
        {
            error = OperandCatalog.IsKnownPrefix(prefix)
                ? TextFormat.Format(CoreText.Address_SuffixNotAllowed, text, suffix, prefix)
                : TextFormat.Format(CoreText.Address_UnknownType, text, prefix, KnownPrefixes());
            return false;
        }

        if (!TryParseNumber(match.Groups["start"].Value, out long start))
        {
            error = TextFormat.Format(CoreText.Address_NumberOutOfRange, text, MaxAddress);
            return false;
        }

        long count = 1;
        if (match.Groups["end"].Success)
        {
            if (!TryParseNumber(match.Groups["end"].Value, out long end) || end < start)
            {
                error = TextFormat.Format(CoreText.Address_RangeEnd, text);
                return false;
            }

            count = end - start + 1;
        }
        else if (match.Groups["count"].Success)
        {
            if (!TryParseNumber(match.Groups["count"].Value, out count) || count < 1)
            {
                error = TextFormat.Format(CoreText.Address_CountMin, text);
                return false;
            }
        }

        if (start > MaxAddress || start + count - 1 > MaxAddress)
        {
            error = TextFormat.Format(CoreText.Address_RangeExceeds, text, MaxAddress);
            return false;
        }

        address = new OperandAddress(info.Type, (int)start, (int)count);
        return true;
    }

    private static bool TryParseNumber(string digits, out long value) =>
        long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static string KnownPrefixes() =>
        string.Join(", ", OperandCatalog.All.Select(candidate => candidate.Prefix).Distinct(StringComparer.Ordinal));
}
