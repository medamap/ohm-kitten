namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Confidence rank of an instruction definition's evidence (instruction ticket
/// item 5). Only the ordering is contractual (higher means better evidenced);
/// the scale steps and any diagnostic thresholds built on them are provisional
/// and stay a later-ticket concern.
/// </summary>
public enum EvidenceConfidence
{
    /// <summary>No evidence recorded.</summary>
    Unverified = 0,

    /// <summary>A single source attests the definition.</summary>
    SingleSource = 1,

    /// <summary>Independent sources corroborate the definition.</summary>
    Corroborated = 2,

    /// <summary>Vendor documentation attests the definition.</summary>
    Documented = 3,
}
