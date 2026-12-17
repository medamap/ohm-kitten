using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>Evaluates expression trees to resolved, unresolved, or error values.</summary>
public interface IExpressionEvaluator
{
    /// <summary>
    /// Evaluates one expression tree. Symbol references resolve through the
    /// context resolver, the current-location node reads the context location
    /// counter, and every other node computes from its children.
    /// </summary>
    /// <param name="node">The expression tree to evaluate.</param>
    /// <param name="context">The location counter and symbol resolver for this evaluation.</param>
    /// <returns>A resolved, unresolved, or error value; never a placeholder.</returns>
    ExpressionValue Evaluate(ExpressionNode node, ExpressionEvaluationContext context);
}
