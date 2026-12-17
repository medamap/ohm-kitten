namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Where one lowering-step argument takes its operand: the closed vocabulary the generic lowering interprets.</summary>
public enum ConditionLoweringArgumentKind
{
    /// <summary>The comparison's left register, passed through opaquely.</summary>
    LeftRegister = 0,

    /// <summary>The comparison's right immediate, whole.</summary>
    RightImmediate = 1,

    /// <summary>The high byte of the comparison's right immediate (16-bit rules).</summary>
    ImmediateHighByte = 2,

    /// <summary>The low byte of the comparison's right immediate (16-bit rules).</summary>
    ImmediateLowByte = 3,

    /// <summary>The register the argument names fixedly.</summary>
    FixedRegister = 4,

    /// <summary>The comparison's right register, passed through opaquely.</summary>
    RightRegister = 5,

    /// <summary>The bit index immediate of a bit-test trigger.</summary>
    BitNumber = 6,

    /// <summary>The left memory-reference operand (indirect register, indirect absolute, or indexed).</summary>
    LeftMemoryOperand = 7,

    /// <summary>A fixed immediate integer value named by the rule.</summary>
    FixedImmediate = 8,
}
