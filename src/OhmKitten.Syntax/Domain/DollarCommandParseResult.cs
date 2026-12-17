using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The outcome of classifying one statement as a $-command: the grammar node
/// plus the structural diagnostics found while framing it. A matched head
/// always yields a node; operand problems travel as diagnostics in emission
/// order (design §8.1), not as errors or exceptions. This ticket frames heads
/// and preserves operand text only, so results currently carry no diagnostics;
/// interpretation diagnostics come from the source resolver and later stages.
/// </summary>
public sealed record DollarCommandParseResult
{
    private DollarCommandParseResult(DollarCommandNode node, IReadOnlyList<Diagnostic> diagnostics)
    {
        Node = node;
        Diagnostics = diagnostics;
    }

    /// <summary>The grammar node; never null.</summary>
    public DollarCommandNode Node { get; }

    /// <summary>The diagnostics in emission order; never null, possibly empty.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool HasDiagnostics => Diagnostics.Count != 0;

    /// <summary>Returns false for a missing result; every constructed result is valid.</summary>
    public bool IsValid => Node is not null && Node.IsValid && Diagnostics is not null;

    /// <summary>Creates one parse result from its node and diagnostics.</summary>
    /// <param name="node">The grammar node; must not be null.</param>
    /// <param name="diagnostics">The diagnostics in emission order; must not be null.</param>
    public static DollarCommandParseResult FromNode(DollarCommandNode node, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(diagnostics);

        return new DollarCommandParseResult(node, diagnostics);
    }
}
