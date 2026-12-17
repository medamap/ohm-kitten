namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One assembler-side state variable a pack declares (E4): a name, the closed value vocabulary, and the initial value. Values are opaque pack-defined names.</summary>
public sealed class AssemblerStateVariable : IEquatable<AssemblerStateVariable>
{
    private readonly string? _name;
    private readonly string? _initialValue;
    private readonly string[] _possibleValues;

    public AssemblerStateVariable(string name, IReadOnlyList<string> possibleValues, string initialValue)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(possibleValues);
        ArgumentNullException.ThrowIfNull(initialValue);

        _name = name;
        _initialValue = initialValue;
        _possibleValues = CopyOf(possibleValues);
    }

    public string Name => _name ?? string.Empty;

    public IReadOnlyList<string> PossibleValues => _possibleValues;

    public string InitialValue => _initialValue ?? string.Empty;

    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_name)
                || string.IsNullOrWhiteSpace(_initialValue)
                || _possibleValues.Length == 0)
            {
                return false;
            }

            var initialKnown = false;
            for (var index = 0; index < _possibleValues.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(_possibleValues[index]))
                {
                    return false;
                }

                if (string.Equals(_possibleValues[index], _initialValue, StringComparison.Ordinal))
                {
                    initialKnown = true;
                }
            }

            return initialKnown;
        }
    }

    public bool Equals(AssemblerStateVariable? other)
    {
        if (other is null)
        {
            return false;
        }

        if (!string.Equals(_name, other._name, StringComparison.Ordinal)
            || !string.Equals(_initialValue, other._initialValue, StringComparison.Ordinal)
            || _possibleValues.Length != other._possibleValues.Length)
        {
            return false;
        }

        for (var index = 0; index < _possibleValues.Length; index++)
        {
            if (!string.Equals(_possibleValues[index], other._possibleValues[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is AssemblerStateVariable other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_name);
        hash.Add(_initialValue);
        for (var index = 0; index < _possibleValues.Length; index++)
        {
            hash.Add(_possibleValues[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(AssemblerStateVariable? left, AssemblerStateVariable? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(AssemblerStateVariable? left, AssemblerStateVariable? right) => !(left == right);

    private static string[] CopyOf(IReadOnlyList<string> source)
    {
        var copy = new string[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
