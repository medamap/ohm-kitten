namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Optional pre-modification applied to the left operand before evaluating a comparison trigger.</summary>
public enum ConditionLoweringLeftModifier
{
    /// <summary>No modification (plain operand comparison).</summary>
    None = 0,

    /// <summary>Decrement the left operand before comparison (such as DEC(r) or DEC(rr)).</summary>
    PreDecrement = 1,

    /// <summary>Increment the left operand before comparison (such as INC(r) or INC(rr)).</summary>
    PreIncrement = 2,
}
