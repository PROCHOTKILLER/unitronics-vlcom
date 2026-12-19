using System.Globalization;
using System.Text.Json.Nodes;
using Vlcom.Core.Ascii;
using Vlcom.Core.Configuration;
using Vlcom.Core.Reporting;
using Vlcom.Core.Transport;

namespace Vlcom.Cli.Commands;

/// <summary>The <c>clock</c> command: reads the controller clock (RC).</summary>
internal static class ClockCommand
{
    /// <summary>Executes the command.</summary>
    /// <param name="context">Command context.</param>
    public static async Task<ToolResult> RunAsync(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ResolvedTarget target = CommandSupport.ResolveTarget(context);
        var result = new ToolResult("clock");
        result.Summary["target"] = target.Name;
        result.Summary["endpoint"] = CommandSupport.DescribeEndpoint(target);

        if (context.Global.DryRun)
        {
            string frame = PcomAsciiCodec.BuildRequest(target.UnitId, "RC", string.Empty);
            result.DryRun = true;
            result.Data = new JsonObject { ["frames"] = new JsonArray { PcomAsciiCodec.Escape(frame) } };
            result.Messages.Add("Tryb --dry-run, nic nie wysłano. Ramka: " + PcomAsciiCodec.Escape(frame));
            return result;
        }

        await using IPcomTransport transport = CommandSupport.CreateTransport(target, context.Global);
        var client = new PcomAsciiClient(transport, target.UnitId);
        PcomClockReading reading = await client.ReadClockAsync(context.Cancellation).ConfigureAwait(false);

        string timestamp = reading.Timestamp.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        result.Data = new JsonObject
        {
            ["timestamp"] = timestamp,
            ["dayOfWeekCode"] = reading.DayOfWeekCode,
            ["raw"] = reading.Raw,
        };

        result.Messages.Add($"Zegar sterownika: {timestamp} (kod dnia tygodnia {reading.DayOfWeekCode.ToString(CultureInfo.InvariantCulture)}, surowo {reading.Raw})");
        return result;
    }
}
