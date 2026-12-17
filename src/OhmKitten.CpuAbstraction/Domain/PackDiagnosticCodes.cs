namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Proposed diagnostic codes for pack loading and verification. The refinements §A catalog owns no pack codes yet; these extend it once accepted.</summary>
public static class PackDiagnosticCodes
{
    /// <summary>Pack schema violation (malformed tables, bad references, duplicate entries, synthesis cycles).</summary>
    public const string SchemaViolation = "OHM-PCK-001";

    /// <summary>Base pack of an inheritance chain cannot be resolved from the supplied packs.</summary>
    public const string UnresolvedBase = "OHM-PCK-002";

    /// <summary>Pack format version is not supported by this contract.</summary>
    public const string UnsupportedFormat = "OHM-PCK-003";

    /// <summary>Verification-kit case mismatch (bytes or diagnostics differ from expectation).</summary>
    public const string VerificationMismatch = "OHM-PCK-004";
}
