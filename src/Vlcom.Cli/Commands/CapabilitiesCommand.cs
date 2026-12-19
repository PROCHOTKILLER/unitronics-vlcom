using System.Globalization;
using System.Text.Json.Nodes;
using Vlcom.Core.Ascii;
using Vlcom.Core.Operands;
using Vlcom.Core.Reporting;

namespace Vlcom.Cli.Commands;

/// <summary>The <c>capabilities</c> command: list of commands and operands with their status (no connection).</summary>
internal static class CapabilitiesCommand
{
    private const string Implemented = "implemented";
    private const string Unverified = "unverified";
    private const string Planned = "planned";

    private sealed record CommandInfo(string Name, string Status, string Stage, string Note);

    // [ARCHITECTURE AND ADR] The "unverified" status applies to commands outside the manufacturer's documentation (ID, CC*, UG/US) and to those
    // whose encoding has not been confirmed on a controller; changing the status requires an entry in the project changelog.
    private static readonly CommandInfo[] Commands =
    [
        new("capabilities", Implemented, "E0", "Lista poleceń i operandów; bez połączenia."),
        new("targets", Implemented, "E0", "Cele z konfiguracji; bez połączenia."),
        new("id", Unverified, "E0", "Polecenie ID spoza dokumentacji producenta; tablica modeli niepełna."),
        new("read", Implemented, "E0", "Odczyt operandów PCOM ASCII; długie zakresy dzielone na zapytania."),
        new("clock", Implemented, "E0", "Odczyt zegara RC; kodowanie BCD potwierdzone na sterowniku Vision."),
        new("watch", Planned, "E1", "Cykliczny odczyt (CSV/JSONL)."),
        new("write", Planned, "E2", "Zapis operandów z polityką bezpieczeństwa i dziennikiem audytowym."),
        new("clock set", Planned, "E2", "Zapis zegara."),
        new("run", Planned, "E2", "Sterowanie RUN (CCR, niepotwierdzone)."),
        new("stop", Planned, "E2", "Sterowanie STOP (CCS, niepotwierdzone)."),
        new("reset", Planned, "E2", "Sterowanie RESET (CCE, niepotwierdzone)."),
        new("init", Planned, "E2", "Inicjalizacja (CCI, niepotwierdzone); wymaga potwierdzenia nazwą celu."),
        new("dt read", Planned, "E3", "Odczyt Data Tables."),
        new("dt write", Planned, "E3", "Zapis Data Tables."),
        new("sd list", Planned, "E5", "Lista plików karty SD (protokół niepubliczny)."),
        new("sd get", Planned, "E5", "Pobranie pliku z karty SD (protokół niepubliczny)."),
    ];

    /// <summary>Builds the command result.</summary>
    /// <param name="context">Command context.</param>
    public static ToolResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var result = new ToolResult("capabilities");

        var commands = new JsonArray();
        foreach (CommandInfo command in Commands)
        {
            commands.Add(new JsonObject
            {
                ["name"] = command.Name,
                ["status"] = command.Status,
                ["stage"] = command.Stage,
                ["note"] = command.Note,
            });
        }

        var operands = new JsonArray();
        foreach (OperandTypeInfo info in OperandCatalog.All)
        {
            operands.Add(new JsonObject
            {
                ["type"] = info.Type.ToString(),
                ["mnemonic"] = info.Mnemonic,
                ["bits"] = info.Width switch
                {
                    OperandWidth.Bit => 1,
                    OperandWidth.Word16 => 16,
                    _ => 32,
                },
                ["signed"] = info.IsSigned,
                ["float"] = info.IsFloat,
                ["asciiReadCode"] = info.AsciiReadCode,
                ["binaryTypeCode"] = info.BinaryTypeCode,
                ["safetyClass"] = info.SafetyClass.ToString(),
                ["asciiRead"] = Implemented,
                ["binaryRead"] = Planned,
                ["write"] = Planned,
            });
        }

        var exitCodes = new JsonObject
        {
            ["ok"] = ExitCodes.Ok,
            ["usage"] = ExitCodes.Usage,
            ["communication"] = ExitCodes.Communication,
            ["protocol"] = ExitCodes.Protocol,
            ["policyDenied"] = ExitCodes.PolicyDenied,
        };

        var limits = new JsonObject
        {
            ["maxBitsPerRequest"] = ReadLimits.MaxBitsPerRequest,
            ["maxWordsPerRequest"] = ReadLimits.MaxWordsPerRequest,
            ["maxDWordsPerRequest"] = ReadLimits.MaxDWordsPerRequest,
        };

        result.Data = new JsonObject
        {
            ["tool"] = ToolResult.ToolName,
            ["version"] = ToolVersion.Current,
            ["schemaVersion"] = ToolResult.SchemaVersion,
            ["commands"] = commands,
            ["operands"] = operands,
            ["exitCodes"] = exitCodes,
            ["readLimits"] = limits,
        };

        result.Summary["version"] = ToolVersion.Current;
        result.Summary["commands"] = Commands.Length;
        result.Summary["operands"] = OperandCatalog.All.Count;

        result.Messages.Add($"vlcom {ToolVersion.Current} (schemaVersion {ToolResult.SchemaVersion.ToString(CultureInfo.InvariantCulture)})");
        result.Messages.Add(string.Empty);
        result.Messages.Add("Polecenia:");
        foreach (string line in CommandSupport.FormatTable(
            ["Polecenie", "Status", "Etap", "Uwagi"],
            Commands.Select(command => new[] { command.Name, command.Status, command.Stage, command.Note }).ToList()))
        {
            result.Messages.Add("  " + line);
        }

        result.Messages.Add(string.Empty);
        result.Messages.Add("Operandy (odczyt ASCII: implemented; odczyt binarny E1 i zapis E2: planned):");
        foreach (string line in CommandSupport.FormatTable(
            ["Operand", "Bity", "Kod ASCII", "Kod #77", "Klasa"],
            OperandCatalog.All.Select(info => new[]
            {
                info.Mnemonic,
                info.Width switch { OperandWidth.Bit => "1", OperandWidth.Word16 => "16", _ => "32" },
                info.AsciiReadCode,
                info.BinaryTypeCode.ToString(CultureInfo.InvariantCulture),
                info.SafetyClass.ToString(),
            }).ToList()))
        {
            result.Messages.Add("  " + line);
        }

        return result;
    }
}
