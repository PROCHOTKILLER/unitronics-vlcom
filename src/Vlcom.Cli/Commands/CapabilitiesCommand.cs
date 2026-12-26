using System.Globalization;
using System.Text.Json.Nodes;
using Vlcom.Cli.Resources;
using Vlcom.Core.Ascii;
using Vlcom.Core.Localization;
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
    // [INTENT AND RATIONALE] Built on every call (not a static field) because the notes are resolved from the UI language,
    // which is applied only after the process has started. Names, statuses and stages are language-independent codes.
    private static CommandInfo[] BuildCommands() =>
    [
        new("capabilities", Implemented, "E0", CliText.Cap_Note_Capabilities),
        new("targets", Implemented, "E0", CliText.Cap_Note_Targets),
        new("id", Unverified, "E0", CliText.Cap_Note_Id),
        new("read", Implemented, "E0", CliText.Cap_Note_Read),
        new("clock", Implemented, "E0", CliText.Cap_Note_Clock),
        new("watch", Planned, "E1", CliText.Cap_Note_Watch),
        new("write", Planned, "E2", CliText.Cap_Note_Write),
        new("clock set", Planned, "E2", CliText.Cap_Note_ClockSet),
        new("run", Planned, "E2", CliText.Cap_Note_Run),
        new("stop", Planned, "E2", CliText.Cap_Note_Stop),
        new("reset", Planned, "E2", CliText.Cap_Note_Reset),
        new("init", Planned, "E2", CliText.Cap_Note_Init),
        new("dt read", Planned, "E3", CliText.Cap_Note_DtRead),
        new("dt write", Planned, "E3", CliText.Cap_Note_DtWrite),
        new("sd list", Planned, "E5", CliText.Cap_Note_SdList),
        new("sd get", Planned, "E5", CliText.Cap_Note_SdGet),
    ];

    /// <summary>Builds the command result.</summary>
    /// <param name="context">Command context.</param>
    public static ToolResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var result = new ToolResult("capabilities");
        CommandInfo[] allCommands = BuildCommands();

        var commands = new JsonArray();
        foreach (CommandInfo command in allCommands)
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
                ["description"] = info.Description,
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

        var languages = new JsonArray();
        foreach (string code in UiLanguage.Supported)
        {
            languages.Add(code);
        }

        result.Data = new JsonObject
        {
            ["tool"] = ToolResult.ToolName,
            ["version"] = ToolVersion.Current,
            ["schemaVersion"] = ToolResult.SchemaVersion,
            ["languages"] = languages,
            ["commands"] = commands,
            ["operands"] = operands,
            ["exitCodes"] = exitCodes,
            ["readLimits"] = limits,
        };

        result.Summary["version"] = ToolVersion.Current;
        result.Summary["commands"] = allCommands.Length;
        result.Summary["operands"] = OperandCatalog.All.Count;

        result.Messages.Add($"vlcom {ToolVersion.Current} (schemaVersion {ToolResult.SchemaVersion.ToString(CultureInfo.InvariantCulture)})");
        result.Messages.Add(string.Empty);
        result.Messages.Add(CliText.Cap_CommandsHeading);
        foreach (string line in CommandSupport.FormatTable(
            [CliText.Cap_Col_Command, CliText.Cap_Col_Status, CliText.Cap_Col_Stage, CliText.Cap_Col_Notes],
            allCommands.Select(command => new[] { command.Name, command.Status, command.Stage, command.Note }).ToList()))
        {
            result.Messages.Add("  " + line);
        }

        result.Messages.Add(string.Empty);
        result.Messages.Add(CliText.Cap_OperandsHeading);
        foreach (string line in CommandSupport.FormatTable(
            [CliText.Cap_Col_Operand, CliText.Cap_Col_Bits, CliText.Cap_Col_AsciiCode, CliText.Cap_Col_BinaryCode, CliText.Cap_Col_Class],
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
