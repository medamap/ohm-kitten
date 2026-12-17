namespace OhmKitten.Syntax.Domain;

public enum ConditionalConditionKind
{
    Numeric,
    StringComparison
}

/// <summary>
/// One parsed $IF condition: either a numeric expression tree (a bare term
/// for truthiness or a comparison of two terms) or a string comparison of two
/// unescaped literal values. The canonical sources attest numeric and string
/// conditions (refinements §D.1) without fixing their grammar, so the operand
/// shapes accepted here are provisional and isolated in
/// <see cref="ConditionalConditionSyntax"/>; this model only pairs the parsed
/// outcome with its kind and stays free of parsing behavior.
/// </summary>
public sealed record ConditionalCondition
{
    private ConditionalCondition(
        ConditionalConditionKind kind,
        ExpressionNode? numericExpression,
        string? leftText,
        string? operatorToken,
        string? rightText)
    {
        Kind = kind;
        NumericExpression = numericExpression;
        LeftText = leftText;
        OperatorToken = operatorToken;
        RightText = rightText;
    }

    public ConditionalConditionKind Kind { get; }

    /// <summary>Is set only for <see cref="ConditionalConditionKind.Numeric"/> conditions.</summary>
    public ExpressionNode? NumericExpression { get; }

    /// <summary>The left unescaped literal; set only for string comparisons.</summary>
    public string? LeftText { get; }

    /// <summary>The comparison token ("=" or "&lt;&gt;"); set only for string comparisons.</summary>
    public string? OperatorToken { get; }

    /// <summary>The right unescaped literal; set only for string comparisons.</summary>
    public string? RightText { get; }

    /// <summary>Returns false for a missing condition; every constructed condition is valid.</summary>
    public bool IsValid => Kind switch
    {
        ConditionalConditionKind.Numeric => NumericExpression is not null,
        ConditionalConditionKind.StringComparison => LeftText is not null
            && (OperatorToken == "=" || OperatorToken == "<>")
            && RightText is not null,
        _ => false
    };

    /// <summary>Creates one numeric $IF condition from its expression tree.</summary>
    /// <param name="numericExpression">The condition tree; must not be null.</param>
    public static ConditionalCondition ForNumeric(ExpressionNode numericExpression)
    {
        ArgumentNullException.ThrowIfNull(numericExpression);

        return new ConditionalCondition(ConditionalConditionKind.Numeric, numericExpression, null, null, null);
    }

    /// <summary>Creates one string-comparison $IF condition from its unescaped sides.</summary>
    /// <param name="leftText">The left literal value; must not be null.</param>
    /// <param name="operatorToken">"=" or "&lt;&gt;"; nothing else is defined.</param>
    /// <param name="rightText">The right literal value; must not be null.</param>
    public static ConditionalCondition ForStringComparison(string leftText, string operatorToken, string rightText)
    {
        ArgumentNullException.ThrowIfNull(leftText);
        ArgumentNullException.ThrowIfNull(rightText);

        if (operatorToken != "=" && operatorToken != "<>")
        {
            throw new ArgumentException("A string comparison takes '=' or '<>' only.", nameof(operatorToken));
        }

        return new ConditionalCondition(
            ConditionalConditionKind.StringComparison,
            null,
            leftText,
            operatorToken,
            rightText);
    }
}
