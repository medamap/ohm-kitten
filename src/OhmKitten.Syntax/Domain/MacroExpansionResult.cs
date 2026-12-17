using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The outcome of one macro-expansion run: the expanded lines (pass-through
/// lines keep their nodes, expanded lines carry extended chains) and the
/// provenance-carrying diagnostics in emission order (design §8.1).
/// </summary>
public sealed record MacroExpansionResult
{
    private MacroExpansionResult(
        IReadOnlyList<ExpandedLineNode> lines,
        IReadOnlyList<ProvenanceDiagnostic> diagnostics)
    {
        Lines = lines;
        Diagnostics = diagnostics;
    }

    /// <summary>The expanded lines in emission order; never null.</summary>
    public IReadOnlyList<ExpandedLineNode> Lines { get; }

    /// <summary>The diagnostics in emission order; never null, possibly empty.</summary>
    public IReadOnlyList<ProvenanceDiagnostic> Diagnostics { get; }

    public bool HasDiagnostics => Diagnostics.Count != 0;

    /// <summary>Returns false for a missing result; every constructed result is valid.</summary>
    public bool IsValid => Lines is not null && Diagnostics is not null;

    /// <summary>Creates one expansion result from its already-separated parts.</summary>
    /// <param name="lines">The expanded lines in emission order; must not be null.</param>
    /// <param name="diagnostics">The diagnostics in emission order; must not be null.</param>
    public static MacroExpansionResult FromLines(
        IReadOnlyList<ExpandedLineNode> lines,
        IReadOnlyList<ProvenanceDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(diagnostics);

        return new MacroExpansionResult(lines, diagnostics);
    }
}
