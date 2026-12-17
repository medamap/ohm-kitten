namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One case's verification outcome plus a mismatch detail (empty unless failed).</summary>
public sealed class CaseVerificationResult : IEquatable<CaseVerificationResult>
{
    private readonly string? _caseId;
    private readonly string? _detail;

    public CaseVerificationResult(string caseId, CaseVerificationOutcome outcome, string detail)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        ArgumentNullException.ThrowIfNull(detail);

        _caseId = caseId;
        Outcome = outcome;
        _detail = detail;
    }

    public string CaseId => _caseId ?? string.Empty;

    public CaseVerificationOutcome Outcome { get; }

    public string Detail => _detail ?? string.Empty;

    public bool Equals(CaseVerificationResult? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_caseId, other._caseId, StringComparison.Ordinal)
            && Outcome == other.Outcome
            && string.Equals(_detail, other._detail, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is CaseVerificationResult other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_caseId, Outcome, _detail);

    public static bool operator ==(CaseVerificationResult? left, CaseVerificationResult? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CaseVerificationResult? left, CaseVerificationResult? right) => !(left == right);
}
