using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>
/// Filters $IF/$IF1/$IF2/$ELSE/$ENDIF conditional assembly over parsed lines.
/// The filter is stateless: the caller supplies the expression evaluator for
/// $IF conditions and a <see cref="ConditionalFilterContext"/> value carrying
/// the pass being preprocessed. Directive lines are consumed, surviving lines
/// keep their nodes and incoming chains, and pairing violations travel as
/// OHM-CND-001 diagnostics in emission order. Only the filter and the session
/// know the stack machine exists.
/// </summary>
public interface IConditionalFilter
{
    /// <summary>
    /// Filters one line sequence: inactive regions are dropped with their
    /// labels, directive lines are consumed (a symbol on a consumed line in
    /// an active region survives as a label-only line), and all other active
    /// lines pass through untouched.
    /// </summary>
    /// <param name="lines">The input lines with incoming chains; never null, holds no nulls.</param>
    /// <param name="evaluator">The expression evaluator for $IF conditions; never null.</param>
    /// <param name="context">The pass, location counter, and symbol resolver; must be valid.</param>
    /// <returns>The surviving lines and diagnostics in emission order.</returns>
    ConditionalFilterResult Filter(
        IReadOnlyList<ExpandedLineNode> lines,
        IExpressionEvaluator evaluator,
        ConditionalFilterContext context);
}
