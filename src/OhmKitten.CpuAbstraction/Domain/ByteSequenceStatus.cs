namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Explicit state of machine-code / synthesized byte-sequence determination for a
/// classified table cell. Prevents silently treating classification-only entries as
/// having fixed encodings.
/// </summary>
public enum ByteSequenceStatus
{
    /// <summary>No instruction exists for this cell (Unsupported).</summary>
    NotApplicable = 0,

    /// <summary>Classified as Native; machine-code encoding belongs to the native instruction table.</summary>
    NativeReferenced = 1,

    /// <summary>Classification is fixed, but the synthesized instruction/byte sequence is not yet harvested.</summary>
    PendingSynthesis = 2,

    /// <summary>Classification itself is undetermined; byte sequence cannot be determined.</summary>
    Unresolved = 3,
}
