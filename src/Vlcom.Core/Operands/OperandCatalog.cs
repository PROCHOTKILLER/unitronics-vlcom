using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Vlcom.Core.Operands;

/// <summary>Operand type metadata.</summary>
/// <param name="Type">The type.</param>
/// <param name="Prefix">Prefix in the text address (e.g. <c>MI</c>, <c>T</c>).</param>
/// <param name="Suffix">Suffix after the dot (<c>Current</c>, <c>Preset</c>) or empty.</param>
/// <param name="Width">Value width.</param>
/// <param name="IsSigned">Whether the integer value is signed.</param>
/// <param name="IsFloat">Whether the value is an IEEE 754 floating-point number.</param>
/// <param name="WordSwapped">Whether the 32-bit value has its 16-bit words swapped on the wire.</param>
/// <param name="AsciiReadCode">PCOM ASCII read code.</param>
/// <param name="BinaryTypeCode">Operand type code in the binary #77 command.</param>
/// <param name="SafetyClass">Safety class.</param>
/// <param name="Description">Human-readable description.</param>
public sealed record OperandTypeInfo(
    OperandType Type,
    string Prefix,
    string Suffix,
    OperandWidth Width,
    bool IsSigned,
    bool IsFloat,
    bool WordSwapped,
    string AsciiReadCode,
    int BinaryTypeCode,
    OperandSafetyClass SafetyClass,
    string Description)
{
    /// <summary>Type abbreviation for display, e.g. <c>MI</c> or <c>T.Current</c>.</summary>
    public string Mnemonic => Suffix.Length == 0 ? Prefix : Prefix + "." + Suffix;

    /// <summary>Formats the address of a single operand, e.g. <c>MI10</c> or <c>T5.Current</c>.</summary>
    /// <param name="index">Operand number.</param>
    public string Format(int index)
    {
        string number = index.ToString(CultureInfo.InvariantCulture);
        return Suffix.Length == 0 ? Prefix + number : Prefix + number + "." + Suffix;
    }
}

/// <summary>Table of operands supported by <c>vlcom</c>.</summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Read codes and binary types come from the manufacturer's documentation (PCOM). The
/// <see cref="OperandTypeInfo.WordSwapped"/> flag is set only for MF, because only for MF does the documentation specify word swapping.
/// [WARNINGS AND CONSEQUENCES] If a measurement on a controller shows word swapping for ML/DW/SL/SDW as well, it is enough to
/// change the flag in this table; the rest of the code stays unchanged.
/// </remarks>
public static class OperandCatalog
{
    /// <summary>All operand types.</summary>
    public static IReadOnlyList<OperandTypeInfo> All { get; } =
    [
        new(OperandType.I, "I", "", OperandWidth.Bit, false, false, false, "RE", 9, OperandSafetyClass.ReadOnly, "Wejścia"),
        new(OperandType.O, "O", "", OperandWidth.Bit, false, false, false, "RA", 10, OperandSafetyClass.Output, "Wyjścia"),
        new(OperandType.MB, "MB", "", OperandWidth.Bit, false, false, false, "RB", 1, OperandSafetyClass.Memory, "Bity pamięci"),
        new(OperandType.SB, "SB", "", OperandWidth.Bit, false, false, false, "GS", 2, OperandSafetyClass.System, "Bity systemowe"),
        new(OperandType.MI, "MI", "", OperandWidth.Word16, true, false, false, "RW", 3, OperandSafetyClass.Memory, "Liczby 16 bit ze znakiem"),
        new(OperandType.SI, "SI", "", OperandWidth.Word16, true, false, false, "GF", 4, OperandSafetyClass.System, "Liczby systemowe 16 bit"),
        new(OperandType.ML, "ML", "", OperandWidth.DWord32, true, false, false, "RNL", 5, OperandSafetyClass.Memory, "Liczby długie 32 bit ze znakiem"),
        new(OperandType.SL, "SL", "", OperandWidth.DWord32, true, false, false, "RNH", 6, OperandSafetyClass.System, "Systemowe liczby długie 32 bit"),
        new(OperandType.DW, "DW", "", OperandWidth.DWord32, false, false, false, "RND", 16, OperandSafetyClass.Memory, "Podwójne słowa 32 bit bez znaku"),
        new(OperandType.SDW, "SDW", "", OperandWidth.DWord32, false, false, false, "RNJ", 17, OperandSafetyClass.System, "Systemowe podwójne słowa 32 bit"),
        new(OperandType.MF, "MF", "", OperandWidth.DWord32, false, true, true, "RNF", 7, OperandSafetyClass.Memory, "Liczby zmiennoprzecinkowe 32 bit"),
        new(OperandType.TimerCurrent, "T", "Current", OperandWidth.DWord32, false, false, false, "GT", 20, OperandSafetyClass.Memory, "Wartość bieżąca timera (10 ms)"),
        new(OperandType.TimerPreset, "T", "Preset", OperandWidth.DWord32, false, false, false, "GP", 21, OperandSafetyClass.Memory, "Wartość zadana timera (10 ms)"),
        new(OperandType.TimerBit, "T", "", OperandWidth.Bit, false, false, false, "RT", 11, OperandSafetyClass.ReadOnly, "Bit timera"),
        new(OperandType.CounterCurrent, "C", "Current", OperandWidth.Word16, false, false, false, "GX", 18, OperandSafetyClass.Memory, "Wartość bieżąca licznika"),
        new(OperandType.CounterPreset, "C", "Preset", OperandWidth.Word16, false, false, false, "GY", 19, OperandSafetyClass.Memory, "Wartość zadana licznika"),
        new(OperandType.CounterBit, "C", "", OperandWidth.Bit, false, false, false, "RM", 12, OperandSafetyClass.ReadOnly, "Bit licznika"),
    ];

    private static readonly Dictionary<OperandType, OperandTypeInfo> ByType = All.ToDictionary(info => info.Type);

    /// <summary>Returns the type metadata.</summary>
    /// <param name="type">Operand type.</param>
    public static OperandTypeInfo Get(OperandType type) =>
        ByType.TryGetValue(type, out OperandTypeInfo? info)
            ? info
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Nieznany typ operandu.");

    /// <summary>Finds a type by prefix and suffix (case-insensitive).</summary>
    /// <param name="prefix">Prefix, e.g. <c>MI</c>, <c>T</c>.</param>
    /// <param name="suffix">Suffix, or <c>null</c>/empty.</param>
    /// <param name="info">The metadata found.</param>
    public static bool TryFind(string prefix, string? suffix, [NotNullWhen(true)] out OperandTypeInfo? info)
    {
        string wantedSuffix = suffix ?? string.Empty;
        foreach (OperandTypeInfo candidate in All)
        {
            if (string.Equals(candidate.Prefix, prefix, StringComparison.OrdinalIgnoreCase)
                && string.Equals(candidate.Suffix, wantedSuffix, StringComparison.OrdinalIgnoreCase))
            {
                info = candidate;
                return true;
            }
        }

        info = null;
        return false;
    }

    /// <summary>Checks whether the prefix is known (with any suffix).</summary>
    /// <param name="prefix">Prefix.</param>
    public static bool IsKnownPrefix(string prefix) =>
        All.Any(candidate => string.Equals(candidate.Prefix, prefix, StringComparison.OrdinalIgnoreCase));
}
