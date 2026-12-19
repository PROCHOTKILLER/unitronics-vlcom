namespace Vlcom.Core.Configuration;

/// <summary>Configuration or target selection error (exit code 1).</summary>
public sealed class VlcomConfigurationException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="code">Issue code from <see cref="Reporting.ToolIssueCodes"/>.</param>
    /// <param name="message">Human-readable description.</param>
    public VlcomConfigurationException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>Issue code in the result envelope.</summary>
    public string Code { get; }
}
