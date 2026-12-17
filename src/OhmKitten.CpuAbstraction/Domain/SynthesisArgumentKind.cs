namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>What one synthesis-step argument carries (E5): a bound outer operand, a fixed register, or a fixed integer.</summary>
public enum SynthesisArgumentKind
{
    /// <summary>One operand of the outer (expanded) instruction, by position.</summary>
    OuterOperand = 0,

    /// <summary>A fixed register name.</summary>
    FixedRegister = 1,

    /// <summary>A fixed integer value.</summary>
    FixedValue = 2,
}
