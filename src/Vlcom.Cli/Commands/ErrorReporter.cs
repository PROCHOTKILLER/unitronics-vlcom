using Vlcom.Cli.Resources;
using Vlcom.Core.Ascii;
using Vlcom.Core.Configuration;
using Vlcom.Core.Operands;
using Vlcom.Core.Reporting;
using Vlcom.Core.Transport;

namespace Vlcom.Cli.Commands;

/// <summary>Maps exceptions to a result envelope and exit code (without a stack trace).</summary>
internal static class ErrorReporter
{
    /// <summary>Whether the exception is a known error that is reported as a command result.</summary>
    /// <param name="ex">The exception.</param>
    public static bool IsHandled(Exception ex) =>
        ex is UsageException
            or VlcomConfigurationException
            or OperandAddressException
            or PcomCommunicationException
            or PcomProtocolException
            or OperationCanceledException
            or InvalidDataException;

    /// <summary>Builds an error result for a known exception.</summary>
    /// <param name="command">Command name (may be empty).</param>
    /// <param name="ex">An exception satisfying <see cref="IsHandled"/>.</param>
    /// <param name="dryRun">Whether it was started with <c>--dry-run</c>.</param>
    public static ToolResult ToResult(string command, Exception ex, bool dryRun)
    {
        ArgumentNullException.ThrowIfNull(ex);

        var result = new ToolResult(string.IsNullOrWhiteSpace(command) ? "none" : command) { DryRun = dryRun };
        switch (ex)
        {
            case UsageException usage:
                result.Fail(ExitCodes.Usage, usage.Code, usage.Message);
                break;
            case VlcomConfigurationException configuration:
                result.Fail(ExitCodes.Usage, configuration.Code, configuration.Message);
                break;
            case OperandAddressException address:
                result.Fail(ExitCodes.Usage, address.Code, address.Message);
                break;
            case PcomCommunicationException communication:
                result.Fail(ExitCodes.Communication, communication.IssueCode, communication.Message);
                break;
            case PcomProtocolException protocol:
                result.Fail(ExitCodes.Protocol, protocol.IssueCode, protocol.Message);
                break;
            case OperationCanceledException:
                result.Fail(ExitCodes.Communication, ToolIssueCodes.CommError, CliText.Cli_Cancelled);
                break;
            default:
                result.Fail(ExitCodes.Usage, ToolIssueCodes.ConfigInvalid, TextFormat.Format(CliText.Cli_ConfigLoad, ex.Message));
                break;
        }

        return result;
    }
}
