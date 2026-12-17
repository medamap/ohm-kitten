using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>Validates structured-block pairing over expanded lines.</summary>
public interface IStructuredBlockValidator
{
    /// <summary>
    /// Classifies the structured statements of each line and checks block
    /// pairing, line-IF bodies, and the nesting limit. Lines pass through
    /// untouched; branch lowering belongs to the M3 lowering.
    /// </summary>
    /// <param name="lines">The expanded lines in source order; never null.</param>
    /// <param name="parser">The statement parser; never null.</param>
    /// <returns>The pass-through lines with occurrences and diagnostics.</returns>
    StructuredValidationResult Validate(
        IReadOnlyList<ExpandedLineNode> lines,
        IStructuredStatementParser parser);
}
