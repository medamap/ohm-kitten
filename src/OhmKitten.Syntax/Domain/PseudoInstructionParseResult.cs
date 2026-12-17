using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The outcome of classifying one statement as a common pseudo-instruction:
/// the grammar node plus the structural diagnostics found while separating
/// its operands. Parsing never fails structurally — a matched mnemonic always
/// yields a node — so operand problems travel as diagnostics (design §8.1),
/// not as errors or exceptions.
/// </summary>
public sealed record PseudoInstructionParseResult
{
    private PseudoInstructionParseResult(PseudoInstructionNode node, IReadOnlyList<Diagnostic> diagnostics)
    {
        Node = node;
        Diagnostics = diagnostics;
    }

    /// <summary>The grammar node; never null.</summary>
    public PseudoInstructionNode Node { get; }

    /// <summary>The diagnostics in emission order; never null, possibly empty.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool HasDiagnostics => Diagnostics.Count != 0;

    /// <summary>Returns false for a missing result; every constructed result is valid.</summary>
    public bool IsValid => Node is not null && Node.IsValid && Diagnostics is not null;

    /// <summary>Creates one parse result from its node and diagnostics.</summary>
    /// <param name="node">The grammar node; must not be null.</param>
    /// <param name="diagnostics">The diagnostics in emission order; must not be null.</param>
    public static PseudoInstructionParseResult FromNode(PseudoInstructionNode node, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(diagnostics);

        return new PseudoInstructionParseResult(node, diagnostics);
    }
}
