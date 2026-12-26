using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Vlcom.Tests;

/// <summary>
/// Guards the translations: every language file has the same keys and the same format placeholders as the English file.
/// </summary>
/// <remarks>
/// [INTENT AND RATIONALE] The test project does not reference the CLI project, so the .resx files are read from disk
/// (the repository root is the directory that holds Directory.Build.props).
/// </remarks>
public sealed partial class ResourceParityTests
{
    private static readonly Regex PlaceholderRegex = new(@"\{(\d+)");

    private static Regex PlaceholderPattern() => PlaceholderRegex;

    [Theory]
    [InlineData("src/Vlcom.Core/Resources/CoreText", "de")]
    [InlineData("src/Vlcom.Core/Resources/CoreText", "pl")]
    [InlineData("src/Vlcom.Cli/Resources/CliText", "de")]
    [InlineData("src/Vlcom.Cli/Resources/CliText", "pl")]
    public void Translation_HasSameKeysAndPlaceholdersAsEnglish(string basePath, string language)
    {
        Dictionary<string, string> english = Load(basePath + ".resx");
        Dictionary<string, string> translated = Load(basePath + "." + language + ".resx");

        Assert.Equal(english.Keys.Order(StringComparer.Ordinal), translated.Keys.Order(StringComparer.Ordinal));

        foreach ((string key, string englishValue) in english)
        {
            string translatedValue = translated[key];
            Assert.True(
                Placeholders(englishValue).SequenceEqual(Placeholders(translatedValue)),
                $"Placeholders of '{key}' differ between en and {language}.");
        }
    }

    [Theory]
    [InlineData("src/Vlcom.Core/Resources/CoreText.resx")]
    [InlineData("src/Vlcom.Core/Resources/CoreText.de.resx")]
    [InlineData("src/Vlcom.Core/Resources/CoreText.pl.resx")]
    [InlineData("src/Vlcom.Cli/Resources/CliText.resx")]
    [InlineData("src/Vlcom.Cli/Resources/CliText.de.resx")]
    [InlineData("src/Vlcom.Cli/Resources/CliText.pl.resx")]
    public void ResourceFile_HasNoEmptyValues(string relativePath)
    {
        Dictionary<string, string> values = Load(relativePath);

        Assert.NotEmpty(values);
        foreach ((string key, string value) in values)
        {
            Assert.False(string.IsNullOrWhiteSpace(value), $"Empty value for '{key}' in {relativePath}.");
        }
    }

    private static int[] Placeholders(string value) =>
        [.. PlaceholderPattern().Matches(value)
            .Cast<Match>()
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .Distinct()
            .Order()];

    private static Dictionary<string, string> Load(string relativePath)
    {
        string path = Path.Combine(FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        XDocument document = XDocument.Load(path);

        return document.Root!
            .Elements("data")
            .ToDictionary(
                data => (string)data.Attribute("name")!,
                data => (string?)data.Element("value") ?? string.Empty,
                StringComparer.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Directory.Build.props was not found above the test output directory.");
    }
}
