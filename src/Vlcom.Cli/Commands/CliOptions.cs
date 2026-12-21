using System.Globalization;
using Vlcom.Cli.Resources;
using Vlcom.Core.Reporting;

namespace Vlcom.Cli.Commands;

/// <summary>Incorrect command-line usage (exit code 1).</summary>
internal sealed class UsageException : Exception
{
    public UsageException(string message, string code = ToolIssueCodes.Usage)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

/// <summary>Global options that can appear anywhere on the command line.</summary>
/// <param name="Json">JSON envelope on stdout.</param>
/// <param name="DryRun">Show read frames without sending them.</param>
/// <param name="Trace">TX/RX frame trace on stderr.</param>
/// <param name="Help">Display help.</param>
/// <param name="Lang">The <c>--lang</c> value (not validated here), or <c>null</c> when the option was not given.</param>
internal sealed record GlobalOptions(bool Json, bool DryRun, bool Trace, bool Help, string? Lang = null)
{
    /// <summary>Extracts global options and returns the remaining arguments in their original order.</summary>
    /// <param name="args">Process arguments.</param>
    public static (GlobalOptions Options, IReadOnlyList<string> Remaining) Extract(IEnumerable<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        bool json = false;
        bool dryRun = false;
        bool trace = false;
        bool help = false;
        string? lang = null;
        var remaining = new List<string>();
        List<string> all = [.. args];

        for (int i = 0; i < all.Count; i++)
        {
            string arg = all[i];

            // [ERROR HANDLING AND EDGE CASES]
            // --lang takes the next argument as its value unless that argument looks like another option; a missing value
            // becomes an empty string, which UiLanguage rejects as an unsupported language (usage error, exit code 1).
            if (arg.StartsWith("--lang=", StringComparison.Ordinal))
            {
                lang = arg["--lang=".Length..];
                continue;
            }

            if (arg == "--lang")
            {
                if (i + 1 < all.Count && !all[i + 1].StartsWith('-'))
                {
                    i++;
                    lang = all[i];
                }
                else
                {
                    lang = string.Empty;
                }

                continue;
            }

            switch (arg)
            {
                case "--json":
                    json = true;
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--trace":
                    trace = true;
                    break;
                case "-h":
                case "--help":
                    help = true;
                    break;
                default:
                    remaining.Add(arg);
                    break;
            }
        }

        return (new GlobalOptions(json, dryRun, trace, help, lang), remaining);
    }
}

/// <summary>Command options: <c>--name value</c>, <c>--name=value</c>, and positional arguments (addresses).</summary>
internal sealed class CliOptions
{
    private static readonly string[] ValueOptions = ["target", "host", "port", "serial", "baud", "unit", "timeout"];

    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly List<string> _positionals = [];

    private CliOptions()
    {
    }

    /// <summary>Positional arguments (e.g. operand addresses).</summary>
    public IReadOnlyList<string> Positionals => _positionals;

    /// <summary>Parses the arguments that follow the command name.</summary>
    /// <param name="args">Arguments without the command name and without global options.</param>
    public static CliOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var options = new CliOptions();
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                options._positionals.Add(arg);
                continue;
            }

            string name = arg[2..];
            string? inlineValue = null;
            int equals = name.IndexOf('=', StringComparison.Ordinal);
            if (equals >= 0)
            {
                inlineValue = name[(equals + 1)..];
                name = name[..equals];
            }

            if (Array.IndexOf(ValueOptions, name) < 0)
            {
                throw new UsageException(TextFormat.Format(CliText.Cli_UnknownOption, name));
            }

            string value;
            if (inlineValue is not null)
            {
                value = inlineValue;
            }
            else if (i + 1 < args.Count)
            {
                i++;
                value = args[i];
            }
            else
            {
                throw new UsageException(TextFormat.Format(CliText.Cli_OptionNeedsValue, name));
            }

            if (!options._values.TryAdd(name, value))
            {
                throw new UsageException(TextFormat.Format(CliText.Cli_OptionRepeated, name));
            }
        }

        return options;
    }

    /// <summary>Returns the option value or <c>null</c>.</summary>
    /// <param name="name">Option name without <c>--</c>.</param>
    public string? Get(string name) => _values.GetValueOrDefault(name);

    /// <summary>Returns the option value as an integer or <c>null</c>.</summary>
    /// <param name="name">Option name without <c>--</c>.</param>
    public int? GetInt(string name)
    {
        string? text = Get(name);
        if (text is null)
        {
            return null;
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
        {
            throw new UsageException(TextFormat.Format(CliText.Cli_NotInteger, name, text), ToolIssueCodes.InvalidArgument);
        }

        return value;
    }
}
