using System.Text.Json;
using System.Text.Json.Nodes;
using Vlcom.Core.Localization;
using Vlcom.Core.Resources;

namespace Vlcom.Core.Reporting;

/// <summary>Severity of an entry in the <see cref="ToolResult.Issues"/> list.</summary>
public enum ToolIssueSeverity
{
    /// <summary>Error: the command did not accomplish its task.</summary>
    Error,

    /// <summary>Warning: the result is usable but needs attention.</summary>
    Warning,

    /// <summary>Information.</summary>
    Info,
}

/// <summary>A single issue reported by a command; <see cref="Code"/> is stable and machine-readable.</summary>
/// <param name="Severity">Severity.</param>
/// <param name="Code">Stable code from <see cref="ToolIssueCodes"/>.</param>
/// <param name="Message">Human-readable description.</param>
/// <param name="Location">Optional location (operand address, target name).</param>
public sealed record ToolIssue(ToolIssueSeverity Severity, string Code, string Message, string? Location = null)
{
    /// <inheritdoc/>
    public override string ToString()
    {
        string severity = Severity switch
        {
            ToolIssueSeverity.Error => CoreText.Severity_Error,
            ToolIssueSeverity.Warning => CoreText.Severity_Warning,
            _ => CoreText.Severity_Info,
        };
        return Location is null
            ? $"[{severity}] {Code}: {Message}"
            : $"[{severity}] {Code}: {Message} ({Location})";
    }
}

/// <summary>A file or resource produced by a command.</summary>
/// <param name="Kind">Kind, e.g. <c>file</c>.</param>
/// <param name="Path">Path.</param>
public sealed record ToolOutput(string Kind, string Path);

/// <summary>
/// Stable issue codes. They are part of the <c>--json</c> contract.
/// </summary>
public static class ToolIssueCodes
{
    /// <summary>Unknown target (<c>--target</c>) in the configuration.</summary>
    public const string TargetUnknown = "TARGET_UNKNOWN";

    /// <summary>Invalid operand address.</summary>
    public const string AddressInvalid = "ADDRESS_INVALID";

    /// <summary>Response timeout exceeded.</summary>
    public const string CommTimeout = "COMM_TIMEOUT";

    /// <summary>Communication error (connection, serial port).</summary>
    public const string CommError = "COMM_ERROR";

    /// <summary>Bad frame checksum.</summary>
    public const string ProtocolChecksum = "PROTOCOL_CHECKSUM";

    /// <summary>Response does not match expectations (wrong Unit ID, code, header, PLC error code).</summary>
    public const string ProtocolUnexpectedReply = "PROTOCOL_UNEXPECTED_REPLY";

    /// <summary>Operation blocked by the safety policy.</summary>
    public const string PolicyDenied = "POLICY_DENIED";

    /// <summary>Feature planned for a later stage.</summary>
    public const string NotImplemented = "NOT_IMPLEMENTED";

    /// <summary>Command outside the manufacturer's documentation, not confirmed on a controller.</summary>
    public const string UnverifiedCommand = "UNVERIFIED_COMMAND";

    /// <summary>Value encoding (e.g. clock BCD) not confirmed on a controller.</summary>
    public const string UnverifiedEncoding = "UNVERIFIED_ENCODING";

    /// <summary>Invalid configuration.</summary>
    public const string ConfigInvalid = "CONFIG_INVALID";

    /// <summary>Incorrect command-line usage.</summary>
    public const string Usage = "USAGE";

    /// <summary>Unknown command.</summary>
    public const string UnknownCommand = "UNKNOWN_COMMAND";

    /// <summary>Invalid argument value.</summary>
    public const string InvalidArgument = "INVALID_ARGUMENT";
}

/// <summary>
/// Command result envelope, serialized as <c>--json</c>.
/// </summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] The fields and their JSON names are a contract for AI agents (<see cref="SchemaVersion"/>).
/// Command-specific data goes into <see cref="Data"/>.
/// </remarks>
public sealed class ToolResult
{
    /// <summary>JSON envelope schema version.</summary>
    public const int SchemaVersion = 1;

    /// <summary>Value of the <c>tool</c> field.</summary>
    public const string ToolName = "vlcom";

    /// <summary>Creates a result for the command with the given name.</summary>
    /// <param name="command">Command name (e.g. <c>read</c>).</param>
    public ToolResult(string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        Command = command;
        Language = UiLanguage.ActiveCode;
    }

    /// <summary>Active UI language code (<c>en</c>, <c>de</c>, <c>pl</c>) the human-readable texts were produced in.</summary>
    /// <remarks>
    /// [ARCHITECTURE AND ADR] Additive envelope field (the <c>language</c> key); <see cref="SchemaVersion"/> stays 1.
    /// Codes, field names and exit codes never depend on it, so agents keep relying on <c>code</c>, not on <c>message</c>.
    /// </remarks>
    public string Language { get; set; }

    /// <summary>Command name.</summary>
    public string Command { get; }

    /// <summary>Process exit code (<see cref="ExitCodes"/>).</summary>
    public int ExitCode { get; set; }

    /// <summary>Whether the command succeeded.</summary>
    public bool Ok => ExitCode == ExitCodes.Ok;

    /// <summary>Whether <c>--dry-run</c> mode was used (nothing was sent to the controller).</summary>
    public bool DryRun { get; set; }

    /// <summary>Files produced.</summary>
    public IList<ToolOutput> Outputs { get; } = [];

    /// <summary>Short numeric and text summary.</summary>
    public IDictionary<string, object?> Summary { get; } = new Dictionary<string, object?>();

    /// <summary>Errors, warnings, and information.</summary>
    public IList<ToolIssue> Issues { get; } = [];

    /// <summary>Lines displayed to the user in text mode.</summary>
    public IList<string> Messages { get; } = [];

    /// <summary>Command-specific data (the <c>data</c> field).</summary>
    public JsonNode? Data { get; set; }

    /// <summary>Whether the issue list contains an error.</summary>
    public bool HasErrors => Issues.Any(issue => issue.Severity == ToolIssueSeverity.Error);

    /// <summary>Adds an issue and returns the same result (fluent style).</summary>
    /// <param name="severity">Severity.</param>
    /// <param name="code">Code from <see cref="ToolIssueCodes"/>.</param>
    /// <param name="message">Description.</param>
    /// <param name="location">Optional location.</param>
    public ToolResult AddIssue(ToolIssueSeverity severity, string code, string message, string? location = null)
    {
        Issues.Add(new ToolIssue(severity, code, message, location));
        return this;
    }

    /// <summary>Adds an error and sets the exit code.</summary>
    /// <param name="exitCode">Process exit code.</param>
    /// <param name="code">Issue code.</param>
    /// <param name="message">Description.</param>
    /// <param name="location">Optional location.</param>
    public ToolResult Fail(int exitCode, string code, string message, string? location = null)
    {
        ExitCode = exitCode;
        return AddIssue(ToolIssueSeverity.Error, code, message, location);
    }
}

/// <summary>Serialization of <see cref="ToolResult"/> to JSON (pure ASCII, non-ASCII characters as \u sequences).</summary>
public static class ToolResultJson
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Writes the result as JSON.</summary>
    /// <param name="result">Command result.</param>
    /// <param name="toolVersion">Tool version (the <c>version</c> field).</param>
    public static string Serialize(ToolResult result, string toolVersion)
    {
        ArgumentNullException.ThrowIfNull(result);

        var outputs = new JsonArray();
        foreach (ToolOutput output in result.Outputs)
        {
            outputs.Add(new JsonObject { ["kind"] = output.Kind, ["path"] = output.Path });
        }

        var summary = new JsonObject();
        foreach (KeyValuePair<string, object?> item in result.Summary)
        {
            summary[item.Key] = item.Value is null ? null : JsonSerializer.SerializeToNode(item.Value, Options);
        }

        var issues = new JsonArray();
        foreach (ToolIssue issue in result.Issues)
        {
            string severity = issue.Severity switch
            {
                ToolIssueSeverity.Error => "error",
                ToolIssueSeverity.Warning => "warning",
                _ => "info",
            };
            issues.Add(new JsonObject
            {
                ["severity"] = severity,
                ["code"] = issue.Code,
                ["message"] = issue.Message,
                ["location"] = issue.Location,
            });
        }

        var messages = new JsonArray();
        foreach (string message in result.Messages)
        {
            messages.Add(message);
        }

        var root = new JsonObject
        {
            ["schemaVersion"] = ToolResult.SchemaVersion,
            ["tool"] = ToolResult.ToolName,
            ["version"] = toolVersion,
            ["language"] = result.Language,
            ["command"] = result.Command,
            ["ok"] = result.Ok,
            ["exitCode"] = result.ExitCode,
            ["dryRun"] = result.DryRun,
            ["outputs"] = outputs,
            ["summary"] = summary,
            ["issues"] = issues,
            ["messages"] = messages,
        };

        if (result.Data is not null)
        {
            root["data"] = result.Data.DeepClone();
        }

        return root.ToJsonString(Options);
    }
}
