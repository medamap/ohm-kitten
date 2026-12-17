using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The outcome of one structured-block validation run: the input lines passed
/// through untouched (lowering belongs to M3), the classified structured
/// occurrences in source order, and the provenance-carrying diagnostics in
/// emission order (design §8.1).
/// </summary>
public sealed record StructuredValidationResult
{
    private StructuredValidationResult(
        IReadOnlyList<ExpandedLineNode> lines,
        IReadOnlyList<StructuredOccurrence> occurrences,
        IReadOnlyList<ProvenanceDiagnostic> diagnostics)
    {
        Lines = lines;
        Occurrences = occurrences;
        Diagnostics = diagnostics;
    }

    /// <summary>The input lines in source order; never null.</summary>
    public IReadOnlyList<ExpandedLineNode> Lines { get; }

    /// <summary>The classified occurrences in source order; never null.</summary>
    public IReadOnlyList<StructuredOccurrence> Occurrences { get; }

    /// <summary>The diagnostics in emission order; never null, possibly empty.</summary>
    public IReadOnlyList<ProvenanceDiagnostic> Diagnostics { get; }

    public bool HasDiagnostics => Diagnostics.Count != 0;

    /// <summary>Returns false for a missing result; every constructed result is valid.</summary>
    public bool IsValid => Lines is not null && Occurrences is not null && Diagnostics is not null;

    /// <summary>Creates one validation result from its already-separated parts.</summary>
    /// <param name="lines">The input lines in source order; must not be null.</param>
    /// <param name="occurrences">The classified occurrences in source order; must not be null.</param>
    /// <param name="diagnostics">The diagnostics in emission order; must not be null.</param>
    public static StructuredValidationResult FromParts(
        IReadOnlyList<ExpandedLineNode> lines,
        IReadOnlyList<StructuredOccurrence> occurrences,
        IReadOnlyList<ProvenanceDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(occurrences);
        ArgumentNullException.ThrowIfNull(diagnostics);

        return new StructuredValidationResult(lines, occurrences, diagnostics);
    }
}
