using System.Globalization;
using System.Text.Json.Nodes;
using Vlcom.Core.Ascii;
using Vlcom.Core.Configuration;
using Vlcom.Core.Reporting;
using Vlcom.Core.Transport;

namespace Vlcom.Cli.Commands;

/// <summary>The <c>id</c> command: controller identification (ID command, not confirmed on hardware).</summary>
internal static class IdCommand
{
    /// <summary>Executes the command.</summary>
    /// <param name="context">Command context.</param>
    public static async Task<ToolResult> RunAsync(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ResolvedTarget target = CommandSupport.ResolveTarget(context);
        var result = new ToolResult("id");
        result.Summary["target"] = target.Name;
        result.Summary["endpoint"] = CommandSupport.DescribeEndpoint(target);

        result.AddIssue(
            ToolIssueSeverity.Warning,
            ToolIssueCodes.UnverifiedCommand,
            "Polecenie ID nie występuje w dokumentacji producenta; format odpowiedzi pochodzi z obserwacji.");

        if (context.Global.DryRun)
        {
            string frame = PcomAsciiCodec.BuildRequest(target.UnitId, "ID", string.Empty);
            result.DryRun = true;
            result.Data = new JsonObject { ["frames"] = new JsonArray { PcomAsciiCodec.Escape(frame) } };
            result.Messages.Add("Tryb --dry-run, nic nie wysłano. Ramka: " + PcomAsciiCodec.Escape(frame));
            return result;
        }

        await using IPcomTransport transport = CommandSupport.CreateTransport(target, context.Global);
        var client = new PcomAsciiClient(transport, target.UnitId);
        PcomIdentity identity = await client.IdentifyAsync(context.Cancellation).ConfigureAwait(false);

        var firmware = new JsonArray();
        foreach (PcomFirmwareEntry entry in identity.Firmware)
        {
            firmware.Add(new JsonObject
            {
                ["major"] = entry.Major,
                ["minor"] = entry.Minor,
                ["build"] = entry.Build,
                ["typeCode"] = entry.TypeCode,
                ["typeName"] = entry.TypeName,
            });
        }

        result.Data = new JsonObject
        {
            ["raw"] = identity.Raw,
            ["modelCode"] = identity.ModelCode,
            ["modelName"] = identity.ModelName,
            ["revision"] = identity.Revision,
            ["firmware"] = firmware,
        };

        result.Messages.Add("Surowa odpowiedź: " + identity.Raw);
        if (identity.ModelCode is null)
        {
            result.AddIssue(
                ToolIssueSeverity.Info,
                ToolIssueCodes.UnverifiedCommand,
                "Model nieznany tablicy narzędzia; pokazano wyłącznie dane surowe.");
        }
        else
        {
            result.Messages.Add($"Model: {identity.ModelCode} ({identity.ModelName ?? "bez nazwy"}), rewizja: {identity.Revision ?? "-"}");
            foreach (PcomFirmwareEntry entry in identity.Firmware)
            {
                string name = entry.TypeName ?? entry.TypeCode;
                result.Messages.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Firmware {name}: {entry.Major}.{entry.Minor}.{entry.Build}"));
            }
        }

        return result;
    }
}
