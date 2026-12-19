namespace Vlcom.Core.Operands;

/// <summary>Vision/Samba controller operand type addressable via PCOM.</summary>
public enum OperandType
{
    /// <summary>Inputs (I).</summary>
    I,

    /// <summary>Outputs (O).</summary>
    O,

    /// <summary>Memory bits (MB).</summary>
    MB,

    /// <summary>System bits (SB).</summary>
    SB,

    /// <summary>Signed 16-bit integers (MI).</summary>
    MI,

    /// <summary>Signed 16-bit system integers (SI).</summary>
    SI,

    /// <summary>Signed 32-bit long integers (ML).</summary>
    ML,

    /// <summary>Signed 32-bit system long integers (SL).</summary>
    SL,

    /// <summary>Unsigned 32-bit double words (DW).</summary>
    DW,

    /// <summary>Unsigned 32-bit system double words (SDW).</summary>
    SDW,

    /// <summary>32-bit floating-point numbers (MF).</summary>
    MF,

    /// <summary>Timer current value (T.Current), unit 10 ms.</summary>
    TimerCurrent,

    /// <summary>Timer preset value (T.Preset), unit 10 ms.</summary>
    TimerPreset,

    /// <summary>Timer bit (T).</summary>
    TimerBit,

    /// <summary>Counter current value (C.Current).</summary>
    CounterCurrent,

    /// <summary>Counter preset value (C.Preset).</summary>
    CounterPreset,

    /// <summary>Counter bit (C).</summary>
    CounterBit,
}

/// <summary>Width of an operand value on the wire.</summary>
public enum OperandWidth
{
    /// <summary>One bit (1 character in an ASCII frame).</summary>
    Bit,

    /// <summary>16 bits (4 hex digits).</summary>
    Word16,

    /// <summary>32 bits (8 hex digits).</summary>
    DWord32,
}

/// <summary>Operand safety class: determines what consent a write requires (stage E2).</summary>
public enum OperandSafetyClass
{
    /// <summary>User memory: a write requires <c>--allow-write</c>.</summary>
    Memory,

    /// <summary>System area: a write also requires <c>--allow-control</c>.</summary>
    System,

    /// <summary>Physical outputs: a write also requires <c>--allow-control</c>.</summary>
    Output,

    /// <summary>Read-only: writing is always forbidden.</summary>
    ReadOnly,
}
