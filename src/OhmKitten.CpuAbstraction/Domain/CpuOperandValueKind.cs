namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>What value one operand position contributes to encoding: the closed structural vocabulary the generic interpreter understands.</summary>
public enum CpuOperandValueKind
{
    /// <summary>The operand carries no encodable value (a fixed token already matched by the pattern).</summary>
    None = 0,

    /// <summary>The operand names a register; encoding uses its code value.</summary>
    Register = 1,

    /// <summary>The operand is an integer; encoding uses its value and notation.</summary>
    Integer = 2,

    /// <summary>The operand is an address (symbol or absolute value); encoding uses the resolved address.</summary>
    Address = 3,

    /// <summary>The operand names a condition code; encoding uses its code value.</summary>
    Condition = 4,
}
