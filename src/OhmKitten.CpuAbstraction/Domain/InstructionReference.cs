namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>References one instruction definition inside a (resolved) pack by mnemonic plus operand-pattern index.</summary>
public readonly struct InstructionReference : IEquatable<InstructionReference>
{
    private readonly string? _mnemonic;

    public InstructionReference(string mnemonic, int patternIndex)
    {
        ArgumentNullException.ThrowIfNull(mnemonic);

        _mnemonic = mnemonic;
        PatternIndex = patternIndex;
    }

    public string Mnemonic => _mnemonic ?? string.Empty;

    public int PatternIndex { get; }

    public bool IsValid => !string.IsNullOrWhiteSpace(_mnemonic) && PatternIndex >= 0;

    public bool Equals(InstructionReference other) =>
        string.Equals(_mnemonic, other._mnemonic, StringComparison.Ordinal) && PatternIndex == other.PatternIndex;

    public override bool Equals(object? obj) => obj is InstructionReference other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_mnemonic, PatternIndex);

    public override string ToString() => string.Concat(
        Mnemonic,
        "#",
        PatternIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static bool operator ==(InstructionReference left, InstructionReference right) => left.Equals(right);

    public static bool operator !=(InstructionReference left, InstructionReference right) => !left.Equals(right);
}
