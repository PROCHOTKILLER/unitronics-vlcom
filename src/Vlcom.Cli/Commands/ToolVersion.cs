using System.Reflection;

namespace Vlcom.Cli.Commands;

/// <summary>Tool version read from assembly metadata (the <c>Version</c> value from Directory.Build.props).</summary>
internal static class ToolVersion
{
    /// <summary>Version without the <c>+commit-hash</c> suffix.</summary>
    public static string Current { get; } = Resolve();

    private static string Resolve()
    {
        string? version = typeof(ToolVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(version))
        {
            return "0.0.0";
        }

        int plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus >= 0 ? version[..plus] : version;
    }
}
