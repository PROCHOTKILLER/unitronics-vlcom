using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using Vlcom.Cli.Resources;
using Vlcom.Core.Localization;
using Vlcom.Core.Reporting;

namespace Vlcom.Cli.Commands;

/// <summary>Application entry point: global options, configuration, command selection, result, and exit code.</summary>
internal static class CommandApp
{
    /// <summary>Executes the command and returns the process exit code.</summary>
    /// <param name="args">Process arguments.</param>
    /// <param name="cancellationToken">Cancellation token (Ctrl+C).</param>
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        ConfigureConsole();

        (GlobalOptions globalOptions, IReadOnlyList<string> remaining) = GlobalOptions.Extract(args);
        string command = remaining.Count > 0 ? remaining[0] : string.Empty;

        ToolResult result;
        try
        {
            // [ARCHITECTURE AND ADR]
            // The language is applied first, inside the same try block: an invalid --lang becomes an ordinary usage error
            // (exit code 1) reported in English, and it takes precedence over --help and the command itself.
            ApplyLanguage(globalOptions);

            if (globalOptions.Help)
            {
                Console.Out.WriteLine(CliText.Help_Text);
                return ExitCodes.Ok;
            }

            if (command.Length == 0)
            {
                throw new UsageException(CliText.Cli_NoCommand);
            }

            CliOptions options = CliOptions.Parse(remaining.Skip(1).ToList());
            var context = new CommandContext(command, options, globalOptions, BuildConfiguration(), cancellationToken);
            result = await DispatchAsync(context).ConfigureAwait(false);
        }
        catch (Exception ex) when (ErrorReporter.IsHandled(ex))
        {
            // [ERROR HANDLING AND EDGE CASES]
            // Without --trace the user gets only the message; the stack trace goes to stderr only on request.
            if (globalOptions.Trace)
            {
                Console.Error.WriteLine(ex);
            }

            result = ErrorReporter.ToResult(command, ex, globalOptions.DryRun);
        }

        ResultWriter.Write(result, globalOptions.Json);
        return result.ExitCode;
    }

    private static Task<ToolResult> DispatchAsync(CommandContext context) => context.Command switch
    {
        "capabilities" => Task.FromResult(CapabilitiesCommand.Run(context)),
        "targets" => Task.FromResult(TargetsCommand.Run(context)),
        "id" => IdCommand.RunAsync(context),
        "read" => ReadCommand.RunAsync(context),
        "clock" => ClockCommand.RunAsync(context),
        _ => throw new UsageException(
            TextFormat.Format(CliText.Cli_UnknownCommand, context.Command),
            ToolIssueCodes.UnknownCommand),
    };

    private static void ApplyLanguage(GlobalOptions options)
    {
        try
        {
            string code = UiLanguage.Resolve(
                options.Lang,
                Environment.GetEnvironmentVariable(UiLanguage.EnvironmentVariable),
                CultureInfo.CurrentUICulture);
            UiLanguage.Apply(code);
        }
        catch (UnsupportedLanguageException ex)
        {
            // [ERROR HANDLING AND EDGE CASES]
            // English is applied so that the error result and its "language" field are consistent.
            UiLanguage.Apply(UiLanguage.English);
            throw new UsageException(ex.Message, ToolIssueCodes.InvalidArgument);
        }
    }

    private static IConfigurationRoot BuildConfiguration() =>
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .AddEnvironmentVariables(prefix: "VLCOM__")
            .Build();

    private static void ConfigureConsole()
    {
        try
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
        catch (IOException)
        {
            // No console attached (e.g. output redirected from a process without a window): the default encoding stays.
        }
    }
}
