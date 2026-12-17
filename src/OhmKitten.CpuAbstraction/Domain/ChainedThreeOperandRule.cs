namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// A pack-declared three-operand chained assignment rule: when the target mnemonic
/// (or a headless extended-notation statement targeting it) receives three operands
/// <c>(op1, op2, op3)</c> and <c>op2</c> is one of <see cref="PivotRegisters"/>,
/// it expands in order into <c>targetMnemonic op2, op3</c> followed by
/// <c>targetMnemonic op1, op2</c>. Completely CPU-agnostic.
/// </summary>
public sealed class ChainedThreeOperandRule : IEquatable<ChainedThreeOperandRule>
{
    private readonly string _targetMnemonic;
    private readonly string[] _pivotRegisters;

    public ChainedThreeOperandRule(string targetMnemonic, IReadOnlyList<string> pivotRegisters)
    {
        ArgumentNullException.ThrowIfNull(targetMnemonic);
        ArgumentNullException.ThrowIfNull(pivotRegisters);

        _targetMnemonic = targetMnemonic;
        _pivotRegisters = CopyOf(pivotRegisters);
    }

    public string TargetMnemonic => _targetMnemonic;

    public IReadOnlyList<string> PivotRegisters => _pivotRegisters;

    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_targetMnemonic) || _pivotRegisters.Length == 0)
            {
                return false;
            }

            for (var index = 0; index < _pivotRegisters.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(_pivotRegisters[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool ContainsPivotRegister(string registerName)
    {
        ArgumentNullException.ThrowIfNull(registerName);
        for (var index = 0; index < _pivotRegisters.Length; index++)
        {
            if (AsciiMnemonic.Equals(_pivotRegisters[index], registerName))
            {
                return true;
            }
        }

        return false;
    }

    public bool Equals(ChainedThreeOperandRule? other)
    {
        if (other is null
            || !AsciiMnemonic.Equals(_targetMnemonic, other._targetMnemonic)
            || _pivotRegisters.Length != other._pivotRegisters.Length)
        {
            return false;
        }

        for (var index = 0; index < _pivotRegisters.Length; index++)
        {
            if (!AsciiMnemonic.Equals(_pivotRegisters[index], other._pivotRegisters[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is ChainedThreeOperandRule other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_targetMnemonic.ToUpperInvariant(), StringComparer.Ordinal);
        for (var index = 0; index < _pivotRegisters.Length; index++)
        {
            hash.Add(_pivotRegisters[index].ToUpperInvariant(), StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(ChainedThreeOperandRule? left, ChainedThreeOperandRule? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(ChainedThreeOperandRule? left, ChainedThreeOperandRule? right) => !(left == right);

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
