namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>How a state condition compares one assembler state variable against an expected value (E4).</summary>
public enum StateConditionOperator
{
    /// <summary>The variable must equal the expected value.</summary>
    Equals = 0,

    /// <summary>The variable must differ from the expected value.</summary>
    NotEquals = 1,
}
