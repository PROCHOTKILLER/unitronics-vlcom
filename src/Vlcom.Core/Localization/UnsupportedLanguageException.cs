namespace Vlcom.Core.Localization;

/// <summary>The requested UI language is not one of <see cref="UiLanguage.Supported"/> (the CLI reports it as a usage error, exit code 1).</summary>
public sealed class UnsupportedLanguageException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="requested">The rejected value as typed by the user.</param>
    /// <param name="message">Description (English, includes the list of supported codes).</param>
    public UnsupportedLanguageException(string requested, string message)
        : base(message)
    {
        Requested = requested;
    }

    /// <summary>The rejected value as typed by the user.</summary>
    public string Requested { get; }
}
