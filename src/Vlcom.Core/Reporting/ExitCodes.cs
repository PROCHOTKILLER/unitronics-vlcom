namespace Vlcom.Core.Reporting;

/// <summary>
/// Constant process exit codes of <c>vlcom</c> (a contract for AI agents and scripts).
/// </summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] The meaning of the codes is part of the <c>--json</c> contract; a backward-incompatible change requires
/// bumping <see cref="ToolResult.SchemaVersion"/>.
/// </remarks>
public static class ExitCodes
{
    /// <summary>Success.</summary>
    public const int Ok = 0;

    /// <summary>Incorrect usage: unknown command or option, bad operand address, configuration error.</summary>
    public const int Usage = 1;

    /// <summary>Communication error: no connection, timeout, serial port error.</summary>
    public const int Communication = 2;

    /// <summary>Protocol or controller error: bad checksum, unexpected response, PLC error code.</summary>
    public const int Protocol = 3;

    /// <summary>Operation blocked by the safety policy.</summary>
    public const int PolicyDenied = 4;
}
