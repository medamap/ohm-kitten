namespace OhmKitten.Common.Domain;

/// <summary>
/// The position chain of one (possibly expanded) line: the origin where its
/// text was written, the $INCLUDE steps that pulled that text in
/// (outermost first), and the macro/repeat expansions that instantiated it
/// (outermost first). Expanded lines keep this chain instead of a single
/// span, so diagnostics and the list output can show original positions —
/// the call side and the definition side alike — rather than transient
/// expanded positions. Published from Common so later responsibilities
/// (structured lowering, list output) can read it without referencing
/// Syntax.
/// </summary>
public sealed record LineProvenance
{
    private LineProvenance(
        SourceLocation origin,
        IReadOnlyList<IncludeFrame> includeChain,
        IReadOnlyList<ExpansionFrame> expansionChain)
    {
        Origin = origin;
        IncludeChain = includeChain;
        ExpansionChain = expansionChain;
    }

    /// <summary>Where the line text was written (file and line, column one).</summary>
    public SourceLocation Origin { get; }

    /// <summary>The $INCLUDE steps, outermost first; never null, possibly empty.</summary>
    public IReadOnlyList<IncludeFrame> IncludeChain { get; }

    /// <summary>The expansion steps, outermost first; never null, possibly empty.</summary>
    public IReadOnlyList<ExpansionFrame> ExpansionChain { get; }

    /// <summary>True when at least one $INCLUDE step is recorded.</summary>
    public bool HasIncludes => IncludeChain.Count != 0;

    /// <summary>True when at least one expansion step is recorded.</summary>
    public bool HasExpansions => ExpansionChain.Count != 0;

    /// <summary>
    /// The innermost expansion step (the scope that owns macro-local labels
    /// on this line), or null for unexpanded lines.
    /// </summary>
    public ExpansionFrame? InnermostExpansion =>
        ExpansionChain.Count == 0 ? null : ExpansionChain[ExpansionChain.Count - 1];

    /// <summary>
    /// The definition-side position: the innermost body line for expanded
    /// lines, the origin otherwise.
    /// </summary>
    public SourceLocation DefinitionSite =>
        InnermostExpansion is { } frame ? frame.DefinitionLocation : Origin;

    /// <summary>
    /// The call-side position: the innermost invocation for expanded lines,
    /// the origin otherwise.
    /// </summary>
    public SourceLocation CallSite =>
        InnermostExpansion is { } frame ? frame.CallLocation : Origin;

    /// <summary>Returns false for a missing chain; every constructed chain is valid.</summary>
    public bool IsValid =>
        Origin.IsValid
        && IncludeChain is not null
        && ExpansionChain is not null;

    /// <summary>Creates the trivial chain of one directly-read line.</summary>
    /// <param name="origin">Where the line text was written; must be valid.</param>
    public static LineProvenance FromOrigin(SourceLocation origin)
    {
        if (!origin.IsValid)
        {
            throw new ArgumentException("A provenance chain requires a valid origin.", nameof(origin));
        }

        return new LineProvenance(origin, Array.Empty<IncludeFrame>(), Array.Empty<ExpansionFrame>());
    }

    /// <summary>Creates one chain from its already-separated parts.</summary>
    /// <param name="origin">Where the line text was written; must be valid.</param>
    /// <param name="includeChain">The $INCLUDE steps, outermost first; must not be null.</param>
    /// <param name="expansionChain">The expansion steps, outermost first; must not be null.</param>
    public static LineProvenance FromParts(
        SourceLocation origin,
        IReadOnlyList<IncludeFrame> includeChain,
        IReadOnlyList<ExpansionFrame> expansionChain)
    {
        if (!origin.IsValid)
        {
            throw new ArgumentException("A provenance chain requires a valid origin.", nameof(origin));
        }

        ArgumentNullException.ThrowIfNull(includeChain);
        ArgumentNullException.ThrowIfNull(expansionChain);

        return new LineProvenance(origin, includeChain, expansionChain);
    }

    /// <summary>
    /// Returns the chain with one $INCLUDE step appended innermost. The
    /// receiver is unchanged.
    /// </summary>
    /// <param name="frame">The step to append; must not be null.</param>
    public LineProvenance WithInclude(IncludeFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        var frames = new IncludeFrame[IncludeChain.Count + 1];
        for (var index = 0; index < IncludeChain.Count; index++)
        {
            frames[index] = IncludeChain[index];
        }

        frames[IncludeChain.Count] = frame;
        return new LineProvenance(Origin, frames, ExpansionChain);
    }

    /// <summary>
    /// Returns the chain with one expansion step appended innermost. The
    /// receiver is unchanged.
    /// </summary>
    /// <param name="frame">The step to append; must not be null.</param>
    public LineProvenance WithExpansion(ExpansionFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        var frames = new ExpansionFrame[ExpansionChain.Count + 1];
        for (var index = 0; index < ExpansionChain.Count; index++)
        {
            frames[index] = ExpansionChain[index];
        }

        frames[ExpansionChain.Count] = frame;
        return new LineProvenance(Origin, IncludeChain, frames);
    }
}
