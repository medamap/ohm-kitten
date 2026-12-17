namespace OhmKitten.Syntax.Domain;

/// <summary>Why a provisional $IF condition text failed to parse.</summary>
public enum ConditionalConditionError
{
    None,
    Empty,
    Malformed,
    UnterminatedString
}

/// <summary>
/// The provisional $IF condition grammar, isolated here because the canonical
/// sources attest numeric and string conditions (refinements §D.1) without
/// fixing their shape. A condition is a bare numeric term (a decimal literal,
/// a symbol name, or the lone current-location "$"), a comparison of two such
/// terms with one of the comparison operators from
/// <see cref="ExpressionOperators"/>, or a string comparison of two quoted
/// literals with "=" or "&lt;&gt;" (quoting follows
/// <see cref="OperandLiteralSyntax"/>). Arithmetic, mixed, and suffixed forms
/// are rejected until the original-manual wording settles them.
/// </summary>
public static class ConditionalConditionSyntax
{
    /// <summary>
    /// Parses one $IF operand region into a condition.
    /// </summary>
    /// <param name="operandText">The trimmed operand region; must not be null.</param>
    /// <param name="condition">The parsed condition on success; null otherwise.</param>
    /// <param name="error">Why parsing failed; None on success.</param>
    /// <param name="detail">The failure detail for the diagnostic; empty on success.</param>
    /// <returns>True with the condition, or false with the failure kind and detail.</returns>
    public static bool TryParseCondition(
        string operandText,
        out ConditionalCondition? condition,
        out ConditionalConditionError error,
        out string detail)
    {
        ArgumentNullException.ThrowIfNull(operandText);

        condition = null;
        error = ConditionalConditionError.None;
        detail = string.Empty;

        operandText = operandText.Trim(' ', '\t');
        if (operandText.Length == 0)
        {
            error = ConditionalConditionError.Empty;
            detail = "a condition is required.";
            return false;
        }

        if (OperandLiteralSyntax.IsQuote(operandText[0]))
        {
            return TryParseStringComparison(operandText, out condition, out error, out detail);
        }

        return TryParseNumericCondition(operandText, out condition, out error, out detail);
    }

    private static bool TryParseStringComparison(
        string text,
        out ConditionalCondition? condition,
        out ConditionalConditionError error,
        out string detail)
    {
        condition = null;

        if (!OperandLiteralSyntax.TryRead(text, 0, out var leftEnd, out var left))
        {
            error = ConditionalConditionError.UnterminatedString;
            detail = "the string literal is unterminated.";
            return false;
        }

        var position = SkipBlanks(text, leftEnd);
        var comparison = MatchComparisonOperator(text, position);
        if (comparison is null)
        {
            error = ConditionalConditionError.Malformed;
            detail = "a string comparison needs '=' or '<>'.";
            return false;
        }

        if (comparison != "=" && comparison != "<>")
        {
            error = ConditionalConditionError.Malformed;
            detail = string.Concat("'", comparison, "' does not compare strings.");
            return false;
        }

        position = SkipBlanks(text, position + comparison.Length);
        if (position >= text.Length || !OperandLiteralSyntax.IsQuote(text[position]))
        {
            error = ConditionalConditionError.Malformed;
            detail = "a string comparison needs two quoted literals.";
            return false;
        }

        if (!OperandLiteralSyntax.TryRead(text, position, out var rightEnd, out var right))
        {
            error = ConditionalConditionError.UnterminatedString;
            detail = "the string literal is unterminated.";
            return false;
        }

        if (SkipBlanks(text, rightEnd) != text.Length)
        {
            error = ConditionalConditionError.Malformed;
            detail = "unexpected text follows the string comparison.";
            return false;
        }

        error = ConditionalConditionError.None;
        detail = string.Empty;
        condition = ConditionalCondition.ForStringComparison(left, comparison, right);
        return true;
    }

    private static bool TryParseNumericCondition(
        string text,
        out ConditionalCondition? condition,
        out ConditionalConditionError error,
        out string detail)
    {
        condition = null;

        var position = 0;
        if (!TryReadTerm(text, ref position, out var left, out detail))
        {
            error = ConditionalConditionError.Malformed;
            return false;
        }

        position = SkipBlanks(text, position);
        if (position == text.Length)
        {
            error = ConditionalConditionError.None;
            detail = string.Empty;
            condition = ConditionalCondition.ForNumeric(left);
            return true;
        }

        var comparison = MatchComparisonOperator(text, position);
        if (comparison is null)
        {
            error = ConditionalConditionError.Malformed;
            detail = string.Concat("'", text.Substring(position), "' is not a comparison.");
            return false;
        }

        position = SkipBlanks(text, position + comparison.Length);
        if (!TryReadTerm(text, ref position, out var right, out detail))
        {
            error = ConditionalConditionError.Malformed;
            return false;
        }

        if (SkipBlanks(text, position) != text.Length)
        {
            error = ConditionalConditionError.Malformed;
            detail = "unexpected text follows the comparison.";
            return false;
        }

        error = ConditionalConditionError.None;
        detail = string.Empty;
        condition = ConditionalCondition.ForNumeric(ExpressionNode.ForBinaryOperation(comparison, left, right));
        return true;
    }

    private static bool TryReadTerm(string text, ref int position, out ExpressionNode term, out string detail)
    {
        term = null!;
        detail = string.Empty;

        position = SkipBlanks(text, position);
        var start = position;
        while (position < text.Length && !IsBlank(text[position]) && !IsComparisonLead(text[position]))
        {
            position++;
        }

        var token = text.Substring(start, position - start);
        if (token.Length == 0)
        {
            detail = "a comparison needs two terms.";
            return false;
        }

        if (IsDecimalToken(token))
        {
            if (!TryParseDecimal(token, out var value))
            {
                detail = string.Concat("the number '", token, "' is out of range.");
                return false;
            }

            term = ExpressionNode.ForNumericLiteral(new NumericLiteral(value, token));
            return true;
        }

        if (token == "$")
        {
            term = ExpressionNode.CurrentLocation;
            return true;
        }

        if (!LineSymbolSyntax.TryValidate(token, out _))
        {
            detail = string.Concat("'", token, "' is not a decimal number or symbol name.");
            return false;
        }

        term = ExpressionNode.ForSymbolReference(token);
        return true;
    }

    private static string? MatchComparisonOperator(string text, int position)
    {
        if (position < 0 || position >= text.Length || !IsComparisonLead(text[position]))
        {
            return null;
        }

        string? candidate = null;
        if (position + 1 < text.Length)
        {
            var pair = text.Substring(position, 2);
            if (pair == "<>" || pair == "<=" || pair == ">=")
            {
                candidate = pair;
            }
        }

        candidate ??= text.Substring(position, 1);

        if (!ExpressionOperators.TryFind(candidate, ExpressionOperatorArity.Binary, out var found)
            || found.Category != ExpressionOperatorCategory.Comparison)
        {
            return null;
        }

        return candidate;
    }

    private static bool IsDecimalToken(string token)
    {
        for (var index = 0; index < token.Length; index++)
        {
            if (token[index] < '0' || token[index] > '9')
            {
                return false;
            }
        }

        return token.Length != 0;
    }

    private static bool TryParseDecimal(string token, out uint value)
    {
        ulong accumulator = 0;
        for (var index = 0; index < token.Length; index++)
        {
            accumulator = accumulator * 10 + (ulong)(token[index] - '0');
            if (accumulator > uint.MaxValue)
            {
                value = 0;
                return false;
            }
        }

        value = (uint)accumulator;
        return true;
    }

    private static int SkipBlanks(string text, int position)
    {
        while (position < text.Length && IsBlank(text[position]))
        {
            position++;
        }

        return position;
    }

    private static bool IsBlank(char value) => value == ' ' || value == '\t';

    private static bool IsComparisonLead(char value) => value == '=' || value == '<' || value == '>';
}
