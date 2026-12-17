namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One pack-declared extended notation (design v1.0 R4, the OHM extended-notation
/// reading of the grammar tickets): a headless statement whose head token carries
/// the separator parses as the target mnemonic with the split items as operands.
/// The rule names only the separator and the canonical target; arity and operand
/// shapes stay with the target instruction patterns, and expansion to canonical
/// instruction sequences stays with the encoder (E5). Loader checks: the rule is
/// well-formed, the (separator, target) pair repeats nowhere in the chain, and
/// the target mnemonic exists in the resolved instructions.
/// </summary>
public sealed class ExtendedNotationRule : IEquatable<ExtendedNotationRule>
{
    private readonly string? _targetMnemonic;

    public ExtendedNotationRule(string targetMnemonic, ExtendedNotationSeparator separator)
    {
        ArgumentNullException.ThrowIfNull(targetMnemonic);

        _targetMnemonic = targetMnemonic;
        Separator = separator;
    }

    /// <summary>The canonical mnemonic whose patterns the split items match.</summary>
    public string TargetMnemonic => _targetMnemonic ?? string.Empty;

    /// <summary>The separator that splits the headless statement into items.</summary>
    public ExtendedNotationSeparator Separator { get; }

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_targetMnemonic)
        && Separator is ExtendedNotationSeparator.Equals or ExtendedNotationSeparator.Comma;

    public bool Equals(ExtendedNotationRule? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_targetMnemonic, other._targetMnemonic, StringComparison.Ordinal)
            && Separator == other.Separator;
    }

    public override bool Equals(object? obj) => obj is ExtendedNotationRule other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_targetMnemonic, Separator);

    public static bool operator ==(ExtendedNotationRule? left, ExtendedNotationRule? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(ExtendedNotationRule? left, ExtendedNotationRule? right) => !(left == right);
}
