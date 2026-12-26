using System.Globalization;
using Vlcom.Core.Localization;
using Vlcom.Core.Resources;

namespace Vlcom.Tests;

/// <summary>Serial collection: these tests change the process-wide default UI culture.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UiCultureSerialGroup
{
    /// <summary>Collection name.</summary>
    public const string Name = "UiCulture";
}

[Collection(UiCultureSerialGroup.Name)]
public sealed class LocalizationTests
{
    [Theory]
    [InlineData("de-DE", "de")]
    [InlineData("de-AT", "de")]
    [InlineData("pl-PL", "pl")]
    [InlineData("en-US", "en")]
    [InlineData("fr-FR", "en")]
    public void Resolve_UsesSystemLanguage_WhenNothingElseIsGiven(string systemCulture, string expected)
    {
        string code = UiLanguage.Resolve(null, null, CultureInfo.GetCultureInfo(systemCulture));

        Assert.Equal(expected, code);
    }

    [Fact]
    public void Resolve_InvariantSystemCulture_FallsBackToEnglish()
    {
        string code = UiLanguage.Resolve(null, null, CultureInfo.InvariantCulture);

        Assert.Equal("en", code);
    }

    [Fact]
    public void Resolve_EnvironmentValue_BeatsSystemLanguage()
    {
        string code = UiLanguage.Resolve(null, "pl", CultureInfo.GetCultureInfo("de-DE"));

        Assert.Equal("pl", code);
    }

    [Fact]
    public void Resolve_RequestedValue_BeatsEnvironmentAndSystem()
    {
        string code = UiLanguage.Resolve("de", "pl", CultureInfo.GetCultureInfo("pl-PL"));

        Assert.Equal("de", code);
    }

    [Theory]
    [InlineData("DE", "de")]
    [InlineData(" pl ", "pl")]
    public void Resolve_IsCaseAndWhitespaceInsensitive(string requested, string expected)
    {
        Assert.Equal(expected, UiLanguage.Resolve(requested, null, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("xx")]
    [InlineData("de-DE")]
    [InlineData("")]
    public void Resolve_UnsupportedRequestedValue_Throws(string requested)
    {
        var ex = Assert.Throws<UnsupportedLanguageException>(() =>
            UiLanguage.Resolve(requested, null, CultureInfo.InvariantCulture));

        Assert.Equal(requested, ex.Requested);
        Assert.Contains("en, de, pl", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("xx")]
    [InlineData("fr")]
    public void Resolve_UnsupportedEnvironmentValue_IsIgnored(string environmentValue)
    {
        string code = UiLanguage.Resolve(null, environmentValue, CultureInfo.GetCultureInfo("pl-PL"));

        Assert.Equal("pl", code);
    }

    [Fact]
    public void Apply_SwitchesResourceLanguage_AndRestoresEnglish()
    {
        string english = CoreText.Severity_Warning;
        try
        {
            UiLanguage.Apply("de");
            string german = CoreText.Severity_Warning;
            Assert.Equal("de", UiLanguage.ActiveCode);
            Assert.NotEqual(english, german);

            UiLanguage.Apply("pl");
            Assert.Equal("pl", UiLanguage.ActiveCode);
            Assert.NotEqual(english, CoreText.Severity_Warning);
            Assert.NotEqual(german, CoreText.Severity_Warning);
        }
        finally
        {
            UiLanguage.Apply("en");
        }

        Assert.Equal("en", UiLanguage.ActiveCode);
        Assert.Equal(english, CoreText.Severity_Warning);
    }

    [Fact]
    public void Apply_UnsupportedCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => UiLanguage.Apply("xx"));
    }
}
