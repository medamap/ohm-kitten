namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One pack's verification report: per-case outcomes in kit order plus counts.
/// The gate opens only when nothing failed and at least one case passed with
/// determined bytes, so an all-undetermined kit never verifies vacuously.
/// </summary>
public sealed class PackVerificationReport : IEquatable<PackVerificationReport>
{
    private readonly CaseVerificationResult[] _results;

    public PackVerificationReport(CpuPackId packId, IReadOnlyList<CaseVerificationResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        PackId = packId;
        _results = CopyOf(results);

        var passed = 0;
        var undetermined = 0;
        var failed = 0;
        for (var index = 0; index < _results.Length; index++)
        {
            var outcome = _results[index] is null ? CaseVerificationOutcome.Failed : _results[index].Outcome;
            if (outcome == CaseVerificationOutcome.Passed)
            {
                passed++;
            }
            else if (outcome == CaseVerificationOutcome.Undetermined)
            {
                undetermined++;
            }
            else
            {
                failed++;
            }
        }

        PassedCount = passed;
        UndeterminedCount = undetermined;
        FailedCount = failed;
    }

    public CpuPackId PackId { get; }

    public IReadOnlyList<CaseVerificationResult> Results => _results;

    public int PassedCount { get; }

    public int UndeterminedCount { get; }

    public int FailedCount { get; }

    /// <summary>The gate predicate: no failures and at least one determined pass.</summary>
    public bool IsAccepted => FailedCount == 0 && PassedCount > 0;

    public bool Equals(PackVerificationReport? other)
    {
        if (other is null || !PackId.Equals(other.PackId) || _results.Length != other._results.Length)
        {
            return false;
        }

        for (var index = 0; index < _results.Length; index++)
        {
            if (!_results[index].Equals(other._results[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is PackVerificationReport other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(PackId);
        for (var index = 0; index < _results.Length; index++)
        {
            hash.Add(_results[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(PackVerificationReport? left, PackVerificationReport? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(PackVerificationReport? left, PackVerificationReport? right) => !(left == right);

    private static CaseVerificationResult[] CopyOf(IReadOnlyList<CaseVerificationResult> source)
    {
        var copy = new CaseVerificationResult[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
