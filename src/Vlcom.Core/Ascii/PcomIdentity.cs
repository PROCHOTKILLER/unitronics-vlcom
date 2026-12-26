using System.Text.RegularExpressions;

namespace Vlcom.Core.Ascii;

/// <summary>Firmware entry from the <c>ID</c> response.</summary>
/// <param name="Major">Major version (3 characters).</param>
/// <param name="Minor">Minor version (3 characters).</param>
/// <param name="Build">Build (2 characters).</param>
/// <param name="TypeCode">Type code (<c>B</c>, <c>P</c>, <c>F</c>, <c>FT</c>, or other).</param>
/// <param name="TypeName">Type name when the code is known; otherwise <c>null</c>.</param>
public sealed record PcomFirmwareEntry(string Major, string Minor, string Build, string TypeCode, string? TypeName);

/// <summary>Interpreted response of the <c>ID</c> command.</summary>
/// <param name="Raw">Raw response data (always populated).</param>
/// <param name="ModelCode">Matched model prefix, or <c>null</c> when the model is unknown.</param>
/// <param name="ModelName">Model name from the table, or <c>null</c>.</param>
/// <param name="Revision">Hardware revision character, or <c>null</c>.</param>
/// <param name="Firmware">Firmware entries (empty when the model is unknown).</param>
public sealed record PcomIdentity(
    string Raw,
    string? ModelCode,
    string? ModelName,
    string? Revision,
    IReadOnlyList<PcomFirmwareEntry> Firmware);

/// <summary>Parser for the <c>ID</c> response.</summary>
/// <remarks>
/// [WARNINGS AND CONSEQUENCES] The <c>ID</c> command does not appear in the manufacturer's documentation (PDF); its format
/// comes from observation. An unknown model is not guessed: only raw data is returned.
/// [TODO] Extend the model table only based on responses from real controllers.
/// </remarks>
public static partial class PcomIdentityParser
{
    private const int LongestModelPrefix = 6;
    private const int ShortestModelPrefix = 2;

    private static readonly Dictionary<string, string> ModelNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["49C3"] = "V570-57-C30/V290-19-C30",
    };

    /// <summary>Interprets the <c>ID</c> response data.</summary>
    /// <param name="data">Response data (without the command code and checksum).</param>
    public static PcomIdentity Parse(string data)
    {
        ArgumentNullException.ThrowIfNull(data);

        // The model prefix is matched from the longest (6 characters) to the shortest (2 characters).
        for (int length = Math.Min(LongestModelPrefix, data.Length); length >= ShortestModelPrefix; length--)
        {
            string prefix = data[..length];
            if (!ModelNames.TryGetValue(prefix, out string? name))
            {
                continue;
            }

            string? revision = data.Length > length ? data[length..(length + 1)] : null;
            string rest = data.Length > length + 1 ? data[(length + 1)..] : string.Empty;
            return new PcomIdentity(data, prefix, name, revision, ParseFirmware(rest));
        }

        return new PcomIdentity(data, null, null, null, []);
    }

    private static List<PcomFirmwareEntry> ParseFirmware(string text)
    {
        var entries = new List<PcomFirmwareEntry>();
        foreach (Match match in FirmwarePattern().Matches(text))
        {
            string typeCode = match.Groups[4].Value;
            string? typeName = typeCode switch
            {
                "B" => "O/S",
                "P" => "Boot",
                "F" => "Factory Boot",
                "FT" => "BinLib",
                _ => null,
            };
            entries.Add(new PcomFirmwareEntry(match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value, typeCode, typeName));
        }

        return entries;
    }

    private static readonly Regex FirmwareRegex =
        new("([0-9x]{3})([0-9x]{3})([0-9x]{2})([A-Z]+)", RegexOptions.CultureInvariant);

    private static Regex FirmwarePattern() => FirmwareRegex;
}
