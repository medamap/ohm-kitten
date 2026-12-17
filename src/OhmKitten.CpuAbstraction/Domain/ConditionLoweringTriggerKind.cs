namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Which condition shape one lowering trigger matches: a register-against-number comparison or a bare condition-code name.</summary>
public enum ConditionLoweringTriggerKind
{
    /// <summary>A comparison of a register leaf against a number leaf (such as A=8 or C&lt;&gt;7).</summary>
    Comparison = 0,

    /// <summary>A bare condition-code leaf (such as IF C).</summary>
    BareCondition = 1,

    /// <summary>A bit-test comparison (such as BIT(n,r)=0 or BIT(n,r)&lt;&gt;1).</summary>
    BitTest = 2,
}
