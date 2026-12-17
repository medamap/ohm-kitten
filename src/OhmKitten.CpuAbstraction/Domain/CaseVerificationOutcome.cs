namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Outcome of verifying one conformance case.</summary>
public enum CaseVerificationOutcome
{
    /// <summary>Every compared expectation matched.</summary>
    Passed = 0,

    /// <summary>Bytes were undetermined and skipped, and diagnostics matched.</summary>
    Undetermined = 1,

    /// <summary>A compared expectation mismatched.</summary>
    Failed = 2,
}
