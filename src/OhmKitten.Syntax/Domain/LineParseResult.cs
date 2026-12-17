using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The outcome of parsing one logical line: the line node plus the
/// diagnostics found while separating it. Parsing never fails
/// structurally — every input yields a node — so line problems travel as
/// diagnostics (design §8.1), not as errors or exceptions.
/// </summary>
public sealed record LineParseResult
{
    private LineParseResult(LineNode line, IReadOnlyList<Diagnostic> diagnostics)
    {
        Line = line;
        Diagnostics = diagnostics;
    }

    /// <summary>The separated line node; never null.</summary>
    public LineNode Line { get; }

    /// <summary>The diagnostics in emission order; never null, possibly empty.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool HasDiagnostics => Diagnostics.Count != 0;

    /// <summary>Returns false for a missing result; every constructed result is valid.</summary>
    public bool IsValid => Line is not null && Line.IsValid && Diagnostics is not null;

    /// <summary>Creates one parse result from its node and diagnostics.</summary>
    /// <param name="line">The separated line node; must not be null.</param>
    /// <param name="diagnostics">The diagnostics in emission order; must not be null.</param>
    public static LineParseResult FromLine(LineNode line, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(diagnostics);

        return new LineParseResult(line, diagnostics);
    }
}
