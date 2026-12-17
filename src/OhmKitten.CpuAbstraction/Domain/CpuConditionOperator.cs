namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Operators of the generic condition tree the lowering contract consumes.</summary>
public enum CpuConditionOperator
{
    /// <summary>Equality comparison.</summary>
    Equal = 0,

    /// <summary>Inequality comparison.</summary>
    NotEqual = 1,

    /// <summary>Less-than comparison.</summary>
    Less = 2,

    /// <summary>Less-than-or-equal comparison.</summary>
    LessOrEqual = 3,

    /// <summary>Greater-than comparison.</summary>
    Greater = 4,

    /// <summary>Greater-than-or-equal comparison.</summary>
    GreaterOrEqual = 5,

    /// <summary>Logical conjunction.</summary>
    And = 6,

    /// <summary>Logical disjunction.</summary>
    Or = 7,
}
