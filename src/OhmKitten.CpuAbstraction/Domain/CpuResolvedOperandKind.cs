namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>What one resolved operand carries into encoding: a register code, an integer, an address, or a condition code.</summary>
public enum CpuResolvedOperandKind
{
    /// <summary>A register code value from the pack register table.</summary>
    RegisterCode = 0,

    /// <summary>A resolved integer value.</summary>
    Integer = 1,

    /// <summary>A resolved address value.</summary>
    Address = 2,

    /// <summary>A condition code value from the pack condition set.</summary>
    ConditionCode = 3,
}
