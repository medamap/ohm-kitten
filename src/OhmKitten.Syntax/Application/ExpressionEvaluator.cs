using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class ExpressionEvaluator : IExpressionEvaluator
{
    private const string IllegalExpressionCode = "OHM-SYN-004";
    private const string IllegalExpressionMessage = "Illegal expression";

    public ExpressionValue Evaluate(ExpressionNode node, ExpressionEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (!context.IsValid)
        {
            throw new ArgumentException("An evaluation context with a symbol resolver is required.", nameof(context));
        }

        return EvaluateNode(node, context);
    }

    private static ExpressionValue EvaluateNode(ExpressionNode node, ExpressionEvaluationContext context)
    {
        switch (node.Kind)
        {
            case ExpressionNodeKind.NumericLiteral:
                return ExpressionValue.Resolved(node.Literal!.Value.Value);
            case ExpressionNodeKind.SymbolReference:
                return context.SymbolResolver.ResolveSymbol(node.Name!);
            case ExpressionNodeKind.RegisterReference:
                return ExpressionValue.Failure(new Error(
                    IllegalExpressionCode,
                    $"{IllegalExpressionMessage}: register '{node.Name}' has no numeric value."));
            case ExpressionNodeKind.CurrentLocation:
                return ExpressionValue.Resolved(context.LocationCounter);
            case ExpressionNodeKind.LineNumber:
                return context.LineNumber.HasValue
                    ? ExpressionValue.Resolved(context.LineNumber.Value)
                    : ExpressionValue.Unresolved();
            case ExpressionNodeKind.MemoryReference:
                return ExpressionValue.Failure(new Error(
                    IllegalExpressionCode,
                    $"{IllegalExpressionMessage}: memory reference has no numeric value."));
            case ExpressionNodeKind.BitTest:
                return ExpressionValue.Failure(new Error(
                    IllegalExpressionCode,
                    $"{IllegalExpressionMessage}: bit test has no numeric value."));
            case ExpressionNodeKind.UnaryOperation:
                return EvaluateUnary(node, context);
            case ExpressionNodeKind.BinaryOperation:
                return EvaluateBinary(node, context);
            default:
                throw new ArgumentOutOfRangeException(nameof(node), "Unknown expression node kind.");
        }
    }

    private static ExpressionValue EvaluateUnary(ExpressionNode node, ExpressionEvaluationContext context)
    {
        if (!ExpressionOperators.TryFind(node.OperatorToken, ExpressionOperatorArity.Unary, out _))
        {
            return UnknownOperator(ExpressionOperatorArity.Unary, node.OperatorToken);
        }

        var operand = EvaluateNode(node.Operand!, context);
        if (!operand.IsResolved)
        {
            return operand;
        }

        return ExpressionValue.Resolved(ApplyUnary(node.OperatorToken!, operand.Value));
    }

    private static ExpressionValue EvaluateBinary(ExpressionNode node, ExpressionEvaluationContext context)
    {
        if (!ExpressionOperators.TryFind(node.OperatorToken, ExpressionOperatorArity.Binary, out _))
        {
            return UnknownOperator(ExpressionOperatorArity.Binary, node.OperatorToken);
        }

        var left = EvaluateNode(node.Left!, context);
        var right = EvaluateNode(node.Right!, context);

        if (left.IsError)
        {
            return left;
        }

        if (right.IsError)
        {
            return right;
        }

        if (!left.IsResolved || !right.IsResolved)
        {
            return ExpressionValue.Unresolved();
        }

        return ApplyBinary(node.OperatorToken!, left.Value, right.Value);
    }

    private static uint ApplyUnary(string operatorToken, uint operand)
    {
        switch (operatorToken)
        {
            case "+":
                return operand;
            case "-":
                return unchecked(0u - operand);
            case "~":
                return ~operand;
            default:
                throw new InvalidOperationException($"The operator table and the evaluator disagree on '{operatorToken}'.");
        }
    }

    private static ExpressionValue ApplyBinary(string operatorToken, uint left, uint right)
    {
        switch (operatorToken)
        {
            case "+":
                return ExpressionValue.Resolved(unchecked(left + right));
            case "-":
                return ExpressionValue.Resolved(unchecked(left - right));
            case "*":
                return ExpressionValue.Resolved(unchecked(left * right));
            case "/":
                return right == 0
                    ? ExpressionValue.Failure(new Error(
                        IllegalExpressionCode,
                        $"{IllegalExpressionMessage}: division by zero."))
                    : ExpressionValue.Resolved(left / right);
            case "=":
                return ExpressionValue.Resolved(left == right ? 1u : 0u);
            case "<>":
                return ExpressionValue.Resolved(left != right ? 1u : 0u);
            case "<":
                return ExpressionValue.Resolved(left < right ? 1u : 0u);
            case ">":
                return ExpressionValue.Resolved(left > right ? 1u : 0u);
            case "<=":
                return ExpressionValue.Resolved(left <= right ? 1u : 0u);
            case ">=":
                return ExpressionValue.Resolved(left >= right ? 1u : 0u);
            case "&":
                return ExpressionValue.Resolved(left & right);
            case "|":
                return ExpressionValue.Resolved(left | right);
            case "^":
                return ExpressionValue.Resolved(left ^ right);
            case "<<":
                return ExpressionValue.Resolved(right >= 32 ? 0u : left << (int)right);
            case ">>":
                return ExpressionValue.Resolved(right >= 32 ? 0u : left >> (int)right);
            default:
                throw new InvalidOperationException($"The operator table and the evaluator disagree on '{operatorToken}'.");
        }
    }

    private static ExpressionValue UnknownOperator(ExpressionOperatorArity arity, string? operatorToken)
    {
        var arityWord = arity == ExpressionOperatorArity.Unary ? "unary" : "binary";
        return ExpressionValue.Failure(new Error(
            IllegalExpressionCode,
            $"{IllegalExpressionMessage}: unknown {arityWord} operator '{operatorToken}'."));
    }
}
