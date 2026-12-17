namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One dialect spelling entry (addendum §2.1 dialect mapping, minimal attachment): a concrete spelling plus the canonical mnemonic it denotes. Operand-notation correspondence and case rules stay later-ticket concerns.</summary>
public sealed class DialectMapping : IEquatable<DialectMapping>
{
    private readonly string? _spelling;
    private readonly string? _canonicalMnemonic;

    public DialectMapping(string spelling, string canonicalMnemonic)
    {
        ArgumentNullException.ThrowIfNull(spelling);
        ArgumentNullException.ThrowIfNull(canonicalMnemonic);

        _spelling = spelling;
        _canonicalMnemonic = canonicalMnemonic;
    }

    public string Spelling => _spelling ?? string.Empty;

    public string CanonicalMnemonic => _canonicalMnemonic ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_spelling) && !string.IsNullOrWhiteSpace(_canonicalMnemonic);

    public bool Equals(DialectMapping? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_spelling, other._spelling, StringComparison.Ordinal)
            && string.Equals(_canonicalMnemonic, other._canonicalMnemonic, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is DialectMapping other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_spelling, _canonicalMnemonic);

    public static bool operator ==(DialectMapping? left, DialectMapping? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(DialectMapping? left, DialectMapping? right) => !(left == right);
}
