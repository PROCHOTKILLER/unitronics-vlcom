using System.Globalization;

namespace Vlcom.Core.Resources;

/// <summary>Formats localized resource templates in a culture-independent way.</summary>
/// <remarks>
/// [INTENT AND RATIONALE] The template language comes from the UI culture (resource lookup), but numbers inside the message
/// must not change shape with the system locale, so formatting always uses the invariant culture.
/// </remarks>
internal static class TextFormat
{
    /// <summary>Formats <paramref name="template"/> with the invariant culture.</summary>
    /// <param name="template">Resource template with <c>{0}</c>-style placeholders.</param>
    /// <param name="args">Placeholder values.</param>
    public static string Format(string template, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, template, args);
}
