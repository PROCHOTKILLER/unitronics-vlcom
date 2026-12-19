using System.Text.Json;
using Vlcom.Core.Reporting;

namespace Vlcom.Cli.Commands;

/// <summary>Writes the command result to stdout/stderr.</summary>
internal static class ResultWriter
{
    private static readonly JsonSerializerOptions DataOptions = new() { WriteIndented = true };

    /// <summary>Prints the result as a JSON envelope or as text.</summary>
    /// <param name="result">Command result.</param>
    /// <param name="json">Whether to use <c>--json</c> mode.</param>
    public static void Write(ToolResult result, bool json)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (json)
        {
            // [INTENT AND RATIONALE] In JSON mode stdout contains only the envelope; the frame trace goes to stderr.
            Console.Out.WriteLine(ToolResultJson.Serialize(result, ToolVersion.Current));
            return;
        }

        foreach (string message in result.Messages)
        {
            Console.Out.WriteLine(message);
        }

        if (result.Messages.Count == 0 && result.Data is not null)
        {
            Console.Out.WriteLine(result.Data.ToJsonString(DataOptions));
        }

        foreach (ToolIssue issue in result.Issues)
        {
            TextWriter writer = issue.Severity == ToolIssueSeverity.Error ? Console.Error : Console.Out;
            writer.WriteLine(issue.ToString());
        }
    }
}
