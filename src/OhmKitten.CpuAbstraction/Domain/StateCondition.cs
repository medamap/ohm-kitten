namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One predicate over assembler state variables that encoding rules consult (E4): a variable name, an equality comparison, and the expected value.</summary>
public sealed class StateCondition : IEquatable<StateCondition>
{
    private readonly string? _variableName;
    private readonly string? _expectedValue;

    public StateCondition(string variableName, StateConditionOperator @operator, string expectedValue)
    {
        ArgumentNullException.ThrowIfNull(variableName);
        ArgumentNullException.ThrowIfNull(expectedValue);

        _variableName = variableName;
        Operator = @operator;
        _expectedValue = expectedValue;
    }

    public string VariableName => _variableName ?? string.Empty;

    public StateConditionOperator Operator { get; }

    public string ExpectedValue => _expectedValue ?? string.Empty;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_variableName)
        && !string.IsNullOrWhiteSpace(_expectedValue)
        && Operator is StateConditionOperator.Equals or StateConditionOperator.NotEquals;

    public bool Equals(StateCondition? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_variableName, other._variableName, StringComparison.Ordinal)
            && Operator == other.Operator
            && string.Equals(_expectedValue, other._expectedValue, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is StateCondition other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_variableName, Operator, _expectedValue);

    public static bool operator ==(StateCondition? left, StateCondition? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(StateCondition? left, StateCondition? right) => !(left == right);
}
