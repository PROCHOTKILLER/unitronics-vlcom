using System.Globalization;
using System.Text.Json.Nodes;
using Vlcom.Core.Configuration;
using Vlcom.Core.Reporting;

namespace Vlcom.Cli.Commands;

/// <summary>The <c>targets</c> command: targets from the configuration and their permissions (no connection).</summary>
internal static class TargetsCommand
{
    /// <summary>Builds the command result.</summary>
    /// <param name="context">Command context.</param>
    public static ToolResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        VlcomOptions options = VlcomOptionsReader.Read(context.Configuration);
        var result = new ToolResult("targets");

        var targets = new JsonArray();
        var rows = new List<string[]>();
        foreach (TargetOptions target in options.Targets)
        {
            bool isTcp = string.Equals(target.Transport, "tcp", StringComparison.OrdinalIgnoreCase);
            string endpoint = isTcp
                ? $"{target.Host}:{target.Port.ToString(CultureInfo.InvariantCulture)}"
                : $"{target.SerialPort}@{target.BaudRate.ToString(CultureInfo.InvariantCulture)}";

            targets.Add(new JsonObject
            {
                ["name"] = target.Name,
                ["transport"] = isTcp ? "tcp" : "serial",
                ["host"] = target.Host,
                ["port"] = isTcp ? target.Port : null,
                ["serialPort"] = target.SerialPort,
                ["baudRate"] = isTcp ? null : target.BaudRate,
                ["unitId"] = target.UnitId,
                ["timeoutMs"] = target.TimeoutMs,
                ["retries"] = target.Retries,
                ["allowWrite"] = target.AllowWrite,
                ["allowControl"] = target.AllowControl,
            });

            rows.Add(
            [
                target.Name,
                isTcp ? "tcp" : "serial",
                endpoint,
                target.UnitId.ToString(CultureInfo.InvariantCulture),
                target.AllowWrite ? "tak" : "nie",
                target.AllowControl ? "tak" : "nie",
            ]);
        }

        result.Data = new JsonObject { ["targets"] = targets };
        result.Summary["count"] = options.Targets.Count;

        if (options.Targets.Count == 0)
        {
            result.Messages.Add("Brak celów w konfiguracji. Dodaj sekcję Targets w appsettings.Local.json albo użyj --host / --serial.");
        }
        else
        {
            foreach (string line in CommandSupport.FormatTable(["Cel", "Transport", "Adres", "UnitId", "Zapis", "Sterowanie"], rows))
            {
                result.Messages.Add(line);
            }
        }

        return result;
    }
}
