using Vlcom.Core.Configuration;
using Vlcom.Core.Operands;

namespace Vlcom.Core.Safety;

/// <summary>Kind of operation from the safety policy's point of view.</summary>
public enum OperationKind
{
    /// <summary>Read: always allowed.</summary>
    Read,

    /// <summary>Write to user memory (MB/MI/ML/MF/DW, data tables, clock).</summary>
    Write,

    /// <summary>Control and system areas (run, stop, reset, O outputs, SB/SI/SL/SDW, Unit ID change).</summary>
    Control,

    /// <summary>Controller initialization (init): control with additional confirmation by target name.</summary>
    Initialize,
}

/// <summary>Safety flags given on the command line.</summary>
/// <param name="AllowWrite">The <c>--allow-write</c> flag.</param>
/// <param name="AllowControl">The <c>--allow-control</c> flag.</param>
/// <param name="ConfirmInit">The <c>--confirm-init</c> value (target name) or <c>null</c>.</param>
public sealed record SafetySwitches(bool AllowWrite = false, bool AllowControl = false, string? ConfirmInit = null)
{
    /// <summary>No flags: only reads are allowed.</summary>
    public static SafetySwitches None { get; } = new();
}

/// <summary>Result of a safety policy evaluation.</summary>
/// <param name="Allowed">Whether the operation is allowed.</param>
/// <param name="Reason">Reason for denial (empty when allowed).</param>
public sealed record SafetyDecision(bool Allowed, string Reason)
{
    /// <summary>Operation allowed.</summary>
    public static SafetyDecision Allow() => new(true, string.Empty);

    /// <summary>Operation denied, with a reason.</summary>
    /// <param name="reason">Reason for denial.</param>
    public static SafetyDecision Deny(string reason) => new(false, reason);
}

/// <summary>Write and control policy. In stage E0 it exists and is tested, but is not wired into the commands.</summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Reads are always allowed. A write requires the <c>--allow-write</c> flag and a configured target
/// with <c>AllowWrite: true</c>. Control additionally requires <c>--allow-control</c> and <c>AllowControl: true</c>. Initialization
/// also requires <c>--confirm-init</c> with the exact target name. An ad hoc target never permits writes or control.
/// </remarks>
public static class SafetyPolicy
{
    /// <summary>Evaluates an operation.</summary>
    /// <param name="operation">Kind of operation.</param>
    /// <param name="target">Selected target.</param>
    /// <param name="switches">Command-line flags.</param>
    public static SafetyDecision Evaluate(OperationKind operation, ResolvedTarget target, SafetySwitches switches)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(switches);

        if (operation == OperationKind.Read)
        {
            return SafetyDecision.Allow();
        }

        if (!Enum.IsDefined(operation))
        {
            return SafetyDecision.Deny("Nieznany rodzaj operacji; domyślnie odmowa.");
        }

        if (target.IsAdHoc)
        {
            return SafetyDecision.Deny("Cel podany ad hoc (--host/--serial) nigdy nie dopuszcza zapisu ani sterowania; użyj celu z konfiguracji.");
        }

        if (!switches.AllowWrite)
        {
            return SafetyDecision.Deny("Brak flagi --allow-write.");
        }

        if (!target.AllowWrite)
        {
            return SafetyDecision.Deny($"Cel '{target.Name}' nie ma AllowWrite: true w konfiguracji.");
        }

        if (operation == OperationKind.Write)
        {
            return SafetyDecision.Allow();
        }

        if (!switches.AllowControl)
        {
            return SafetyDecision.Deny("Sterowanie i obszary systemowe wymagają flagi --allow-control.");
        }

        if (!target.AllowControl)
        {
            return SafetyDecision.Deny($"Cel '{target.Name}' nie ma AllowControl: true w konfiguracji.");
        }

        if (operation == OperationKind.Initialize
            && !string.Equals(switches.ConfirmInit, target.Name, StringComparison.Ordinal))
        {
            return SafetyDecision.Deny($"Inicjalizacja wymaga --confirm-init z dokładną nazwą celu '{target.Name}'.");
        }

        return SafetyDecision.Allow();
    }

    /// <summary>
    /// Classifies a write to an operand: <see cref="OperationKind.Write"/> for user memory,
    /// <see cref="OperationKind.Control"/> for outputs and system areas, <c>null</c> for read-only operands.
    /// </summary>
    /// <param name="safetyClass">Operand safety class.</param>
    public static OperationKind? ClassifyWrite(OperandSafetyClass safetyClass) => safetyClass switch
    {
        OperandSafetyClass.Memory => OperationKind.Write,
        OperandSafetyClass.System => OperationKind.Control,
        OperandSafetyClass.Output => OperationKind.Control,
        _ => null,
    };
}
