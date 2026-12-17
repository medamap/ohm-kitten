namespace OhmKitten.Syntax.Domain;

/// <summary>
/// One comma-separated (C switch: also colon-separated for DB/DM/DW) operand
/// item of a common pseudo-instruction: either a string literal or an opaque
/// expression text slice.
/// </summary>
public sealed record PseudoInstructionOperand
{
    private PseudoInstructionOperand(PseudoInstructionOperandKind kind, string text, string? literalValue)
    {
        Kind = kind;
        Text = text;
        LiteralValue = literalValue;
    }

    /// <summary>Whether this item is a string literal or an opaque expression text.</summary>
    public PseudoInstructionOperandKind Kind { get; }

    /// <summary>The exact item source slice with surrounding blanks removed; never empty.</summary>
    public string Text { get; }

    /// <summary>
    /// The unescaped inner content of a string literal; null for expression-text items.
    /// </summary>
    public string? LiteralValue { get; }

    /// <summary>Returns false for a missing node; every constructed node is valid.</summary>
    public bool IsValid =>
        Text is not null
        && Text.Length != 0
        && (Kind != PseudoInstructionOperandKind.StringLiteral || LiteralValue is not null)
        && (Kind != PseudoInstructionOperandKind.ExpressionText || LiteralValue is null);

    /// <summary>Creates one string-literal operand item.</summary>
    /// <param name="text">The exact source slice including its quotes; must not be empty.</param>
    /// <param name="literalValue">The unescaped inner content; must not be null.</param>
    public static PseudoInstructionOperand FromStringLiteral(string text, string literalValue)
    {
        if (text is null || text.Length == 0)
        {
            throw new ArgumentException("An operand requires non-empty text.", nameof(text));
        }

        ArgumentNullException.ThrowIfNull(literalValue);

        return new PseudoInstructionOperand(PseudoInstructionOperandKind.StringLiteral, text, literalValue);
    }

    /// <summary>Creates one opaque expression-text operand item.</summary>
    /// <param name="text">The exact source slice; must not be empty.</param>
    public static PseudoInstructionOperand FromExpressionText(string text)
    {
        if (text is null || text.Length == 0)
        {
            throw new ArgumentException("An operand requires non-empty text.", nameof(text));
        }

        return new PseudoInstructionOperand(PseudoInstructionOperandKind.ExpressionText, text, null);
    }
}
