namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>What kind of right operand one comparison lowering trigger matches.</summary>
public enum ConditionLoweringRightKind
{
    /// <summary>An immediate numeric value within RightWidthBits.</summary>
    Immediate = 0,

    /// <summary>A register operand of the comparison's width.</summary>
    Register = 1,

    /// <summary>An unadorned decimal zero literal ("0") only, enabling notation-dependent optimizations.</summary>
    ZeroLiteral = 2,
}
