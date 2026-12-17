namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One state change point defined in pack data (E4): the pseudo-instruction or mode-switch mnemonic that triggers it, the variable it sets, and the new value.</summary>
public sealed class StateTransition : IEquatable<StateTransition>
{
    private readonly string? _triggerMnemonic;
    private readonly string? _variableName;
    private readonly string? _newValue;

    public StateTransition(string triggerMnemonic, string variableName, string newValue)
    {
        ArgumentNullException.ThrowIfNull(triggerMnemonic);
        ArgumentNullException.ThrowIfNull(variableName);
        ArgumentNullException.ThrowIfNull(newValue);

        _triggerMnemonic = triggerMnemonic;
        _variableName = variableName;
        _newValue = newValue;
    }

    public string TriggerMnemonic => _triggerMnemonic ?? string.Empty;

    public string VariableName => _variableName ?? string.Empty;

    public string NewValue => _newValue ?? string.Empty;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_triggerMnemonic)
        && !string.IsNullOrWhiteSpace(_variableName)
        && !string.IsNullOrWhiteSpace(_newValue);

    public bool Equals(StateTransition? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_triggerMnemonic, other._triggerMnemonic, StringComparison.Ordinal)
            && string.Equals(_variableName, other._variableName, StringComparison.Ordinal)
            && string.Equals(_newValue, other._newValue, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is StateTransition other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_triggerMnemonic, _variableName, _newValue);

    public static bool operator ==(StateTransition? left, StateTransition? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(StateTransition? left, StateTransition? right) => !(left == right);
}
