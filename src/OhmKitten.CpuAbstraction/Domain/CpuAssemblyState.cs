namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// The current assembler-side state threaded through pack interpretation (E4).
/// Immutable: transitions return a new state. Unknown variables read as absent
/// rather than throwing, so the encoder can diagnose them. Entries enumerate in
/// ordinal name order for determinism.
/// </summary>
public sealed class CpuAssemblyState : IEquatable<CpuAssemblyState>
{
    private readonly string[] _names;
    private readonly string[] _values;

    private CpuAssemblyState(string[] names, string[] values)
    {
        _names = names;
        _values = values;
    }

    /// <summary>The empty state: no variable is set.</summary>
    public static CpuAssemblyState Empty { get; } = new(Array.Empty<string>(), Array.Empty<string>());

    /// <summary>Builds the state holding every declared variable at its initial value.</summary>
    public static CpuAssemblyState FromInitialValues(IReadOnlyList<AssemblerStateVariable> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);

        var state = Empty;
        for (var index = 0; index < variables.Count; index++)
        {
            var variable = variables[index];
            if (variable is null || !variable.IsValid)
            {
                continue;
            }

            state = state.With(variable.Name, variable.InitialValue);
        }

        return state;
    }

    public int Count => _names.Length;

    public bool TryGetValue(string variableName, out string value)
    {
        ArgumentNullException.ThrowIfNull(variableName);

        for (var index = 0; index < _names.Length; index++)
        {
            if (string.Equals(_names[index], variableName, StringComparison.Ordinal))
            {
                value = _values[index];
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    /// <summary>Evaluates one state condition against this state. Unknown variables never match.</summary>
    public bool Satisfies(StateCondition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);

        if (!TryGetValue(condition.VariableName, out var current))
        {
            return false;
        }

        var equal = string.Equals(current, condition.ExpectedValue, StringComparison.Ordinal);
        return condition.Operator == StateConditionOperator.Equals ? equal : !equal;
    }

    /// <summary>Returns the state with one variable set, keeping ordinal name order.</summary>
    public CpuAssemblyState With(string variableName, string value)
    {
        ArgumentNullException.ThrowIfNull(variableName);
        ArgumentNullException.ThrowIfNull(value);

        var names = new string[_names.Length + 1];
        var values = new string[_values.Length + 1];
        var inserted = false;
        var target = 0;
        for (var index = 0; index < _names.Length; index++)
        {
            var comparison = string.Compare(_names[index], variableName, StringComparison.Ordinal);
            if (comparison == 0)
            {
                continue;
            }

            if (!inserted && comparison > 0)
            {
                names[target] = variableName;
                values[target] = value;
                target++;
                inserted = true;
            }

            names[target] = _names[index];
            values[target] = _values[index];
            target++;
        }

        if (!inserted)
        {
            names[target] = variableName;
            values[target] = value;
            target++;
        }

        if (target != names.Length)
        {
            Array.Resize(ref names, target);
            Array.Resize(ref values, target);
        }

        return new CpuAssemblyState(names, values);
    }

    public bool Equals(CpuAssemblyState? other)
    {
        if (other is null || _names.Length != other._names.Length)
        {
            return false;
        }

        for (var index = 0; index < _names.Length; index++)
        {
            if (!string.Equals(_names[index], other._names[index], StringComparison.Ordinal)
                || !string.Equals(_values[index], other._values[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is CpuAssemblyState other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        for (var index = 0; index < _names.Length; index++)
        {
            hash.Add(_names[index]);
            hash.Add(_values[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(CpuAssemblyState? left, CpuAssemblyState? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuAssemblyState? left, CpuAssemblyState? right) => !(left == right);
}
