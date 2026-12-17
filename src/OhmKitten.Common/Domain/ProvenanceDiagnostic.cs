namespace OhmKitten.Common.Domain;

/// <summary>
/// One structured diagnostic paired with the position chain of the line it
/// belongs to. The diagnostic location stays the primary original position
/// (the call side for caller errors, the definition side for body errors),
/// while the chain lets later stages show the other side too — never a
/// transient expanded position.
/// </summary>
public sealed record ProvenanceDiagnostic
{
    private ProvenanceDiagnostic(Diagnostic diagnostic, LineProvenance provenance)
    {
        Diagnostic = diagnostic;
        Provenance = provenance;
    }

    /// <summary>The structured diagnostic; always valid.</summary>
    public Diagnostic Diagnostic { get; }

    /// <summary>The position chain of the diagnosed line; always valid.</summary>
    public LineProvenance Provenance { get; }

    /// <summary>Returns false for a missing pair; every constructed pair is valid.</summary>
    public bool IsValid => Diagnostic.IsValid && Provenance is not null && Provenance.IsValid;

    /// <summary>Creates one provenance-carrying diagnostic from its parts.</summary>
    /// <param name="diagnostic">The structured diagnostic; must be valid.</param>
    /// <param name="provenance">The position chain; must not be null.</param>
    public static ProvenanceDiagnostic FromParts(Diagnostic diagnostic, LineProvenance provenance)
    {
        if (!diagnostic.IsValid)
        {
            throw new ArgumentException("A provenance diagnostic requires a valid diagnostic.", nameof(diagnostic));
        }

        ArgumentNullException.ThrowIfNull(provenance);

        if (!provenance.IsValid)
        {
            throw new ArgumentException("A provenance diagnostic requires a valid provenance chain.", nameof(provenance));
        }

        return new ProvenanceDiagnostic(diagnostic, provenance);
    }
}
