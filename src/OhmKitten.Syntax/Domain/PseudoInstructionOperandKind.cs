namespace OhmKitten.Syntax.Domain;

/// <summary>The two operand item shapes a common pseudo-instruction accepts.</summary>
public enum PseudoInstructionOperandKind
{
    /// <summary>A quoted string literal; its bytes are fixed at a later stage from the effective encoding.</summary>
    StringLiteral,

    /// <summary>
    /// An expression kept as exact source text. No expression-text parser
    /// exists yet, so the text stays opaque here and later stages interpret it.
    /// </summary>
    ExpressionText
}
