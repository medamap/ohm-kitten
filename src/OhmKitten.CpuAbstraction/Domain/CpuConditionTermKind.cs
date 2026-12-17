namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>What one condition-tree leaf holds: a number, a name (symbol, register, or flag, resolved by lowering against the pack), or the current address.</summary>
public enum CpuConditionTermKind
{
    /// <summary>An unsigned integer.</summary>
    Number = 0,

    /// <summary>A name resolved by lowering.</summary>
    Name = 1,

    /// <summary>The current assembly address.</summary>
    CurrentAddress = 2,

    /// <summary>A memory reference operand such as (HL), (BC), (DE), (nn), or (IX+d).</summary>
    MemoryReference = 3,

    /// <summary>A bit-test operand such as BIT(n,r) or BIT(n,(DE)).</summary>
    BitTest = 4,

    /// <summary>A pre-decremented operand such as DEC(r) or DEC(rr).</summary>
    PreDecrement = 5,

    /// <summary>A pre-incremented operand such as INC(r) or INC(rr).</summary>
    PreIncrement = 6,
}
