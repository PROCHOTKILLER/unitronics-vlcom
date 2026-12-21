using System.Text.Json.Nodes;
using Vlcom.Cli.Resources;
using Vlcom.Core.Ascii;
using Vlcom.Core.Configuration;
using Vlcom.Core.Operands;
using Vlcom.Core.Reporting;
using Vlcom.Core.Transport;

namespace Vlcom.Cli.Commands;

/// <summary>The <c>read</c> command: reads operands (read-only).</summary>
internal static class ReadCommand
{
    /// <summary>Executes the command.</summary>
    /// <param name="context">Command context.</param>
    public static async Task<ToolResult> RunAsync(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Options.Positionals.Count == 0)
        {
            throw new UsageException(CliText.Read_NeedAddress);
        }

        var addresses = new List<OperandAddress>();
        foreach (string text in context.Options.Positionals)
        {
            addresses.Add(OperandAddress.Parse(text));
        }

        ResolvedTarget target = CommandSupport.ResolveTarget(context);
        var result = new ToolResult("read");
        result.Summary["target"] = target.Name;
        result.Summary["endpoint"] = CommandSupport.DescribeEndpoint(target);

        if (context.Global.DryRun)
        {
            var frames = new JsonArray();
            foreach (OperandAddress address in addresses)
            {
                foreach (PlannedRead planned in PcomReadPlanner.Plan(target.UnitId, address))
                {
                    string escaped = PcomAsciiCodec.Escape(planned.Frame);
                    frames.Add(escaped);
                    result.Messages.Add($"{address.Display}: {escaped}");
                }
            }

            result.DryRun = true;
            result.Summary["frames"] = frames.Count;
            result.Data = new JsonObject { ["target"] = target.Name, ["frames"] = frames };
            result.Messages.Add(CliText.Cli_DryRunNothingSent);
            return result;
        }

        await using IPcomTransport transport = CommandSupport.CreateTransport(target, context.Global);
        var client = new PcomAsciiClient(transport, target.UnitId);

        var values = new JsonArray();
        var rows = new List<string[]>();
        foreach (OperandAddress address in addresses)
        {
            IReadOnlyList<OperandValue> read = await client.ReadAsync(address, context.Cancellation).ConfigureAwait(false);
            foreach (OperandValue value in read)
            {
                values.Add(CommandSupport.ToJson(value));
                rows.Add([value.Name, CommandSupport.FormatValue(value.Value), value.Raw]);
            }
        }

        result.Summary["values"] = values.Count;
        result.Data = new JsonObject { ["target"] = target.Name, ["values"] = values };
        foreach (string line in CommandSupport.FormatTable([CliText.Read_Col_Operand, CliText.Read_Col_Value, CliText.Read_Col_Raw], rows))
        {
            result.Messages.Add(line);
        }

        result.Messages.Add(TextFormat.Format(CliText.Read_Count, values.Count));
        return result;
    }
}
