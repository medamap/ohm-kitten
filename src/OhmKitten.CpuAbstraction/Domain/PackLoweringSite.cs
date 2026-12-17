using OhmKitten.Common.Domain;

namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Where one lowering lands: the sequence base address, the skip target
/// (address plus the hidden-label symbol the session allocated for it), one
/// hidden-label symbol per branch position for chained branches, and the
/// source structured statement's provenance chain. The chain passes through
/// untouched: every lowered step, hidden branches included, inherits it
/// as-is, and lowering diagnostics pair with it, so diagnostics trace the
/// original statement instead of transient generated positions (OHM-0014).
/// </summary>
public sealed class PackLoweringSite : IEquatable<PackLoweringSite>
{
    private readonly string? _targetSymbol;
    private readonly string[] _branchLabels;

    public PackLoweringSite(
        LineProvenance provenance,
        int sequenceBaseAddress,
        int targetAddress,
        string targetSymbol,
        IReadOnlyList<string> branchLabels)
        : this(provenance, sequenceBaseAddress, targetAddress, targetSymbol, branchLabels, false, null)
    {
    }

    public PackLoweringSite(
        LineProvenance provenance,
        int sequenceBaseAddress,
        int targetAddress,
        string targetSymbol,
        IReadOnlyList<string> branchLabels,
        bool branchOnTrue,
        string? fallThroughSymbol = null)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(targetSymbol);
        ArgumentNullException.ThrowIfNull(branchLabels);

        Provenance = provenance;
        SequenceBaseAddress = sequenceBaseAddress;
        TargetAddress = targetAddress;
        _targetSymbol = targetSymbol;
        _branchLabels = CopyOf(branchLabels);
        BranchOnTrue = branchOnTrue;
        FallThroughSymbol = fallThroughSymbol;
    }

    /// <summary>The source statement's chain, inherited as-is by every lowered step and diagnostic.</summary>
    public LineProvenance Provenance { get; }

    /// <summary>Where the lowered sequence starts; branch sites derive from it plus check sizes.</summary>
    public int SequenceBaseAddress { get; }

    /// <summary>Where the skip branch lands; drives the E7 reach check.</summary>
    public int TargetAddress { get; }

    /// <summary>The hidden-label symbol the session allocated at the target; skip branches reference it.</summary>
    public string TargetSymbol => _targetSymbol ?? string.Empty;

    /// <summary>One hidden-label symbol per branch position, in order; chained branches reference the next position's label.</summary>
    public IReadOnlyList<string> BranchLabels => _branchLabels;

    /// <summary>When false (default), branches skip to TargetSymbol on condition-false; when true, branches jump to TargetSymbol on condition-true.</summary>
    public bool BranchOnTrue { get; }

    /// <summary>Optional hidden-label symbol immediately after this condition sequence (for ChainToFallThrough steps).</summary>
    public string? FallThroughSymbol { get; }

    public bool IsValid
    {
        get
        {
            if (Provenance is null
                || !Provenance.IsValid
                || SequenceBaseAddress < 0
                || TargetAddress < 0
                || string.IsNullOrWhiteSpace(_targetSymbol)
                || (FallThroughSymbol is not null && string.IsNullOrWhiteSpace(FallThroughSymbol)))
            {
                return false;
            }

            for (var index = 0; index < _branchLabels.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(_branchLabels[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(PackLoweringSite? other)
    {
        if (other is null
            || !Provenance.Equals(other.Provenance)
            || SequenceBaseAddress != other.SequenceBaseAddress
            || TargetAddress != other.TargetAddress
            || !string.Equals(_targetSymbol, other._targetSymbol, StringComparison.Ordinal)
            || BranchOnTrue != other.BranchOnTrue
            || !string.Equals(FallThroughSymbol, other.FallThroughSymbol, StringComparison.Ordinal)
            || _branchLabels.Length != other._branchLabels.Length)
        {
            return false;
        }

        for (var index = 0; index < _branchLabels.Length; index++)
        {
            if (!string.Equals(_branchLabels[index], other._branchLabels[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is PackLoweringSite other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Provenance);
        hash.Add(SequenceBaseAddress);
        hash.Add(TargetAddress);
        hash.Add(_targetSymbol);
        hash.Add(BranchOnTrue);
        hash.Add(FallThroughSymbol);
        for (var index = 0; index < _branchLabels.Length; index++)
        {
            hash.Add(_branchLabels[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(PackLoweringSite? left, PackLoweringSite? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(PackLoweringSite? left, PackLoweringSite? right) => !(left == right);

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
