namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One relative-branch range rule (E7): the branch kind it governs, the
/// reachable displacement span, and the out-of-range handling. Displacements
/// are signed bytes measured from the address immediately following the branch
/// instruction (the Z80 JR convention; provisional for wider ISAs).
/// </summary>
public sealed class BranchRangeRule : IEquatable<BranchRangeRule>
{
    private readonly string? _branchKind;
    private readonly string? _fallbackBranchKind;

    public BranchRangeRule(
        string branchKind,
        int minDisplacement,
        int maxDisplacement,
        BranchOutOfRangeAction outOfRange,
        string? fallbackBranchKind)
    {
        ArgumentNullException.ThrowIfNull(branchKind);

        _branchKind = branchKind;
        _fallbackBranchKind = fallbackBranchKind;
        MinDisplacement = minDisplacement;
        MaxDisplacement = maxDisplacement;
        OutOfRange = outOfRange;
    }

    public string BranchKind => _branchKind ?? string.Empty;

    public int MinDisplacement { get; }

    public int MaxDisplacement { get; }

    public BranchOutOfRangeAction OutOfRange { get; }

    public string? FallbackBranchKind => _fallbackBranchKind;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_branchKind)
        && MinDisplacement <= MaxDisplacement
        && OutOfRange is BranchOutOfRangeAction.Error or BranchOutOfRangeAction.Fallback
        && (OutOfRange != BranchOutOfRangeAction.Fallback || !string.IsNullOrWhiteSpace(_fallbackBranchKind));

    /// <summary>Whether a displacement in bytes reaches under this rule.</summary>
    public bool Reaches(int displacement) => displacement >= MinDisplacement && displacement <= MaxDisplacement;

    public bool Equals(BranchRangeRule? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_branchKind, other._branchKind, StringComparison.Ordinal)
            && MinDisplacement == other.MinDisplacement
            && MaxDisplacement == other.MaxDisplacement
            && OutOfRange == other.OutOfRange
            && string.Equals(_fallbackBranchKind, other._fallbackBranchKind, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is BranchRangeRule other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(
        _branchKind,
        MinDisplacement,
        MaxDisplacement,
        OutOfRange,
        _fallbackBranchKind);

    public static bool operator ==(BranchRangeRule? left, BranchRangeRule? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(BranchRangeRule? left, BranchRangeRule? right) => !(left == right);
}
