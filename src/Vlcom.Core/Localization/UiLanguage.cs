using System.Globalization;
using Vlcom.Core.Resources;

namespace Vlcom.Core.Localization;

/// <summary>
/// UI language selection for messages shown to the user: <c>en</c> (default), <c>de</c>, <c>pl</c>.
/// </summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Precedence: <c>--lang</c> value, then the <c>VLCOM_LANG</c> environment variable, then the system UI
/// language (two-letter ISO code), then English. Only <see cref="CultureInfo.CurrentUICulture"/> and
/// <see cref="CultureInfo.DefaultThreadCurrentUICulture"/> are changed; <see cref="CultureInfo.CurrentCulture"/> stays as it is, and
/// every number and date in the output is formatted with the invariant culture, so the output stays deterministic.
/// Command names, option names, issue codes, exit codes and JSON property names are never translated.
/// </remarks>
public static class UiLanguage
{
    /// <summary>English (neutral resource language).</summary>
    public const string English = "en";

    /// <summary>German.</summary>
    public const string German = "de";

    /// <summary>Polish.</summary>
    public const string Polish = "pl";

    /// <summary>Name of the environment variable that selects the UI language.</summary>
    public const string EnvironmentVariable = "VLCOM_LANG";

    private static volatile string _active = English;

    /// <summary>Language codes supported by the tool, in display order.</summary>
    public static IReadOnlyList<string> Supported { get; } = [English, German, Polish];

    /// <summary>Code of the language applied by <see cref="Apply"/> (the <c>language</c> field of the JSON envelope).</summary>
    public static string ActiveCode => _active;

    /// <summary>Selects the language code from the three sources.</summary>
    /// <param name="requested">The <c>--lang</c> value, or <c>null</c> when the option was not given.</param>
    /// <param name="environmentValue">Value of <c>VLCOM_LANG</c>, or <c>null</c>.</param>
    /// <param name="systemUiCulture">System UI culture (<see cref="CultureInfo.CurrentUICulture"/> at startup).</param>
    /// <returns>One of <see cref="Supported"/>.</returns>
    /// <exception cref="UnsupportedLanguageException"><paramref name="requested"/> is not a supported code.</exception>
    public static string Resolve(string? requested, string? environmentValue, CultureInfo systemUiCulture)
    {
        ArgumentNullException.ThrowIfNull(systemUiCulture);

        if (requested is not null)
        {
            return Normalize(requested) ?? throw new UnsupportedLanguageException(requested, DescribeUnsupported(requested));
        }

        // [ERROR HANDLING AND EDGE CASES]
        // An unsupported value in the environment (or an unsupported system language) must never break the tool: it is ignored.
        if (Normalize(environmentValue) is { } fromEnvironment)
        {
            return fromEnvironment;
        }

        return Normalize(systemUiCulture.TwoLetterISOLanguageName) ?? English;
    }

    /// <summary>Applies the language to the current process (UI culture of the current and of future threads).</summary>
    /// <param name="code">One of <see cref="Supported"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="code"/> is not a supported code.</exception>
    public static void Apply(string code)
    {
        string normalized = Normalize(code) ?? throw new ArgumentException(DescribeUnsupported(code), nameof(code));

        CultureInfo culture;
        try
        {
            culture = CultureInfo.GetCultureInfo(normalized);
        }
        catch (CultureNotFoundException)
        {
            // [ERROR HANDLING AND EDGE CASES]
            // Hosts running in invariant-globalization mode (some Linux containers) have no de/pl cultures: English is used.
            normalized = English;
            culture = CultureInfo.InvariantCulture;
        }

        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        _active = normalized;
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        foreach (string code in Supported)
        {
            if (string.Equals(code, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }

        return null;
    }

    private static string DescribeUnsupported(string value)
    {
        // [INTENT AND RATIONALE] The error is always English: it is raised before a valid language is known.
        string format = CoreText.ResourceManager.GetString(nameof(CoreText.Language_Unsupported), CultureInfo.InvariantCulture)
            ?? nameof(CoreText.Language_Unsupported);
        return string.Format(CultureInfo.InvariantCulture, format, value, string.Join(", ", Supported));
    }
}
