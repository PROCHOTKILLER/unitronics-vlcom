using System.Text;
using Microsoft.Extensions.Configuration;
using Vlcom.Core.Reporting;

namespace Vlcom.Cli.Commands;

/// <summary>Application entry point: global options, configuration, command selection, result, and exit code.</summary>
internal static class CommandApp
{
    private const string HelpText = """
        vlcom - klient PCOM dla sterowników Unitronics Vision/Samba (etap E0: tylko odczyt)

        Użycie:
          vlcom <polecenie> [argumenty] [opcje]

        Polecenia:
          capabilities               lista poleceń i operandów oraz ich status (bez połączenia)
          targets                    cele z konfiguracji (appsettings.json, appsettings.Local.json, VLCOM__*)
          id                         identyfikacja sterownika (polecenie ID, niepotwierdzone na sprzęcie)
          read <adres> [<adres>...]  odczyt operandów, np. MI10:5  MB0..15  MF2  T5.Current
          clock                      odczyt zegara sterownika (RC)

        Wybór celu (dokładnie jedna z opcji):
          --target <nazwa>           cel z konfiguracji (dopuszcza --unit i --timeout)
          --host <adres> [--port N]  cel ad hoc TCP (domyślnie port 20256), tylko odczyt
          --serial <port> [--baud N] cel ad hoc na porcie szeregowym (domyślnie 57600), tylko odczyt

        Opcje:
          --unit <n>                 UnitID sterownika (0-255)
          --timeout <ms>             limit czasu jednej próby
          --json                     wynik jako koperta JSON na stdout
          --dry-run                  pokaż ramki odczytu bez wysyłania
          --trace                    wypisz ramki TX/RX na stderr
          -h, --help                 ta pomoc

        Kody wyjścia: 0 sukces, 1 błędne użycie, 2 błąd komunikacji, 3 błąd protokołu lub sterownika, 4 blokada polityki.

        Przykłady:
          vlcom capabilities --json
          vlcom id --target sim --trace
          vlcom read MI10:5 MB0..15 MF2 --target sim
          vlcom read MI0 --host 127.0.0.1 --dry-run
        """;

    /// <summary>Executes the command and returns the process exit code.</summary>
    /// <param name="args">Process arguments.</param>
    /// <param name="cancellationToken">Cancellation token (Ctrl+C).</param>
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        ConfigureConsole();

        (GlobalOptions globalOptions, IReadOnlyList<string> remaining) = GlobalOptions.Extract(args);
        string command = remaining.Count > 0 ? remaining[0] : string.Empty;

        if (globalOptions.Help)
        {
            Console.Out.WriteLine(HelpText);
            return ExitCodes.Ok;
        }

        ToolResult result;
        try
        {
            if (command.Length == 0)
            {
                throw new UsageException("Brak polecenia. Użyj: vlcom --help.");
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
            $"Nieznane polecenie '{context.Command}'. Użyj: vlcom --help.",
            ToolIssueCodes.UnknownCommand),
    };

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
