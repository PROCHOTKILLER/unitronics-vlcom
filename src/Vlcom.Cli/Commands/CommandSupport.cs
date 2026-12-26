using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Vlcom.Cli.Resources;
using Vlcom.Core.Configuration;
using Vlcom.Core.Operands;
using Vlcom.Core.Transport;

namespace Vlcom.Cli.Commands;

/// <summary>Shared command elements: target selection, transport, text and JSON formatting.</summary>
internal static class CommandSupport
{
    /// <summary>Selects the target based on <c>--target</c>, <c>--host</c>, or <c>--serial</c>.</summary>
    /// <param name="context">Command context.</param>
    public static ResolvedTarget ResolveTarget(CommandContext context)
    {
        VlcomOptions options = VlcomOptionsReader.Read(context.Configuration);
        var selection = new TargetSelection(
            context.Options.Get("target"),
            context.Options.Get("host"),
            context.Options.GetInt("port"),
            context.Options.Get("serial"),
            context.Options.GetInt("baud"),
            context.Options.GetInt("unit"),
            context.Options.GetInt("timeout"));
        return TargetResolver.Resolve(options, selection);
    }

    /// <summary>Creates the transport for the target; with <c>--trace</c> it wraps it in a decorator that writes frames to stderr.</summary>
    /// <param name="target">Selected target.</param>
    /// <param name="globalOptions">Global options.</param>
    public static IPcomTransport CreateTransport(ResolvedTarget target, GlobalOptions globalOptions)
    {
        IPcomTransport transport;
        if (target.Transport == PcomTransportKind.Tcp)
        {
            string host = target.Host ?? throw new UsageException(CliText.Cli_NoHost);
            transport = new TcpPcomTransport(host, target.Port, target.ToTransportOptions());
        }
        else
        {
            transport = new SerialPcomTransport(target.ToSerialSettings(), target.ToTransportOptions());
        }

        return globalOptions.Trace
            ? new TracingPcomTransport(transport, line => Console.Error.WriteLine("[trace] " + line))
            : transport;
    }

    /// <summary>Describes the target address for display (no passwords; the target has no credentials).</summary>
    /// <param name="target">The target.</param>
    public static string DescribeEndpoint(ResolvedTarget target) =>
        target.Transport == PcomTransportKind.Tcp
            ? $"{target.Host}:{target.Port.ToString(CultureInfo.InvariantCulture)}"
            : $"{target.SerialPort}@{target.BaudRate.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Converts an operand value to a JSON node; non-finite floating-point numbers yield <c>null</c>.</summary>
    /// <param name="value">Logical operand value.</param>
    public static JsonNode? ToJsonValue(object value) => value switch
    {
        bool flag => JsonValue.Create(flag),
        long number => JsonValue.Create(number),
        float real when float.IsFinite(real) => JsonNode.Parse(RoundTripText.Format(real)),
        _ => null,
    };

    /// <summary>Formats an operand value for the text table.</summary>
    /// <param name="value">Logical operand value.</param>
    public static string FormatValue(object value) => value switch
    {
        bool flag => flag ? "1" : "0",
        long number => number.ToString(CultureInfo.InvariantCulture),
        float real => RoundTripText.Format(real),
        _ => string.Empty,
    };

    /// <summary>JSON representation of a single read value.</summary>
    /// <param name="value">The value that was read.</param>
    public static JsonObject ToJson(OperandValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new JsonObject
        {
            ["operand"] = value.Info.Mnemonic,
            ["address"] = value.Address,
            ["name"] = value.Name,
            ["value"] = ToJsonValue(value.Value),
            ["raw"] = value.Raw,
        };
    }

    /// <summary>Builds a text table with aligned columns.</summary>
    /// <param name="headers">Column headers.</param>
    /// <param name="rows">Rows (as many cells as there are headers).</param>
    public static IEnumerable<string> FormatTable(IReadOnlyList<string> headers, IReadOnlyList<string[]> rows)
    {
        var widths = new int[headers.Count];
        for (int column = 0; column < headers.Count; column++)
        {
            widths[column] = headers[column].Length;
            foreach (string[] row in rows)
            {
                widths[column] = Math.Max(widths[column], row[column].Length);
            }
        }

        yield return FormatRow(headers, widths);
        foreach (string[] row in rows)
        {
            yield return FormatRow(row, widths);
        }
    }

    private static string FormatRow(IReadOnlyList<string> cells, int[] widths)
    {
        var line = new StringBuilder();
        for (int column = 0; column < cells.Count; column++)
        {
            if (column > 0)
            {
                line.Append("  ");
            }

            line.Append(column == cells.Count - 1 ? cells[column] : cells[column].PadRight(widths[column]));
        }

        return line.ToString();
    }
}
