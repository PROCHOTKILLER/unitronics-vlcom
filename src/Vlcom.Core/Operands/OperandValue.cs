namespace Vlcom.Core.Operands;

/// <summary>The value read from a single operand.</summary>
/// <param name="Info">Type metadata.</param>
/// <param name="Address">Operand number.</param>
/// <param name="Value">Logical value: <see cref="bool"/> (bits), <see cref="long"/> (integers), or <see cref="float"/> (MF).</param>
/// <param name="Raw">Raw value after any word swapping: <c>0</c>/<c>1</c> for bits, 4 or 8 hex digits for numbers.</param>
public sealed record OperandValue(OperandTypeInfo Info, int Address, object Value, string Raw)
{
    /// <summary>Full operand name, e.g. <c>MI10</c>.</summary>
    public string Name => Info.Format(Address);
}
