namespace OhmKitten.Syntax.Domain;

public enum ExpressionNodeKind
{
    NumericLiteral,
    SymbolReference,
    RegisterReference,
    CurrentLocation,
    LineNumber,
    MemoryReference,
    BitTest,
    UnaryOperation,
    BinaryOperation
}

/// <summary>An immutable, tagged expression-tree node with no parser or evaluation behavior.</summary>
public sealed record ExpressionNode
{
    private ExpressionNode(
        ExpressionNodeKind kind,
        NumericLiteral? literal = null,
        string? name = null,
        string? operatorToken = null,
        ExpressionNode? operand = null,
        ExpressionNode? left = null,
        ExpressionNode? right = null)
    {
        Kind = kind;
        Literal = literal;
        Name = name;
        OperatorToken = operatorToken;
        Operand = operand;
        Left = left;
        Right = right;
    }

    public ExpressionNodeKind Kind { get; }

    /// <summary>Is set only for <see cref="ExpressionNodeKind.NumericLiteral"/> nodes.</summary>
    public NumericLiteral? Literal { get; }

    /// <summary>Exact name text for symbol or register references; interpreted according to <see cref="Kind"/>.</summary>
    public string? Name { get; }

    /// <summary>Exact operator token for unary or binary nodes; its meaning is defined outside this model.</summary>
    public string? OperatorToken { get; }

    /// <summary>The child of a unary operation.</summary>
    public ExpressionNode? Operand { get; }

    /// <summary>The left child of a binary operation.</summary>
    public ExpressionNode? Left { get; }

    /// <summary>The right child of a binary operation.</summary>
    public ExpressionNode? Right { get; }

    /// <summary>A shared node representing the current location counter (<c>$</c>).</summary>
    public static ExpressionNode CurrentLocation { get; } = new(ExpressionNodeKind.CurrentLocation);

    /// <summary>A shared node representing the current source line number (<c>$NO</c>).</summary>
    public static ExpressionNode LineNumber { get; } = new(ExpressionNodeKind.LineNumber);

    public static ExpressionNode ForMemoryReference(ExpressionNode address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return new ExpressionNode(ExpressionNodeKind.MemoryReference, operand: address);
    }

    public static ExpressionNode ForBitTest(ExpressionNode bit, ExpressionNode target)
    {
        ArgumentNullException.ThrowIfNull(bit);
        ArgumentNullException.ThrowIfNull(target);
        return new ExpressionNode(ExpressionNodeKind.BitTest, left: bit, right: target);
    }

    public static ExpressionNode ForNumericLiteral(NumericLiteral literal)
    {
        if (!literal.IsValid)
        {
            throw new ArgumentException("A numeric literal with an original source spelling is required.", nameof(literal));
        }

        return new ExpressionNode(ExpressionNodeKind.NumericLiteral, literal: literal);
    }

    public static ExpressionNode ForSymbolReference(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new ExpressionNode(ExpressionNodeKind.SymbolReference, name: name);
    }

    public static ExpressionNode ForRegisterReference(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new ExpressionNode(ExpressionNodeKind.RegisterReference, name: name);
    }

    public static ExpressionNode ForUnaryOperation(string operatorToken, ExpressionNode operand)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operatorToken);
        ArgumentNullException.ThrowIfNull(operand);
        return new ExpressionNode(
            ExpressionNodeKind.UnaryOperation,
            operatorToken: operatorToken,
            operand: operand);
    }

    public static ExpressionNode ForBinaryOperation(
        string operatorToken,
        ExpressionNode left,
        ExpressionNode right)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operatorToken);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new ExpressionNode(
            ExpressionNodeKind.BinaryOperation,
            operatorToken: operatorToken,
            left: left,
            right: right);
    }
}
