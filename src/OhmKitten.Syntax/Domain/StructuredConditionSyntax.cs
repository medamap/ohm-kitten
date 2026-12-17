namespace OhmKitten.Syntax.Domain;

/// <summary>Why a structured condition text failed to parse.</summary>
public enum StructuredConditionError
{
    None,
    Empty,
    Malformed,
    IllegalLogical
}

/// <summary>
/// Parser for structured control-flow conditions (manual ■構造化制御文,
/// design §2.2 / §4.1). A condition is one comparison (or a bare term for
/// truthiness) joined by the AND/OR words: AND binds tighter than OR, both
/// associate to the left. Terms may be general numeric expressions (including
/// 1-character ASCII literals, unary signs, suffixed/prefixed radices,
/// compound arithmetic/bitwise/shift expressions, <c>$</c>, and <c>$NO</c>),
/// memory references (<c>(DE)</c>, <c>(BC)</c>, <c>(nn)</c>, etc.), or
/// <c>BIT(b, target)</c> bit-test predicates. Register/flag names remain
/// symbol references so CPU-specific lowering stays in CpuAbstraction
/// (design §4.2).
/// </summary>
public static class StructuredConditionSyntax
{
    /// <summary>
    /// Parses one structured operand region into a condition tree using default
    /// expression options.
    /// </summary>
    public static bool TryParseCondition(
        string operandText,
        bool allowLogical,
        out ExpressionNode? condition,
        out StructuredConditionError error,
        out string detail) =>
        TryParseCondition(operandText, allowLogical, new ExpressionParserOptions(), out condition, out error, out detail);

    /// <summary>
    /// Parses one structured operand region into a condition tree using the
    /// supplied expression parser options (Y and % switches).
    /// </summary>
    public static bool TryParseCondition(
        string operandText,
        bool allowLogical,
        ExpressionParserOptions options,
        out ExpressionNode? condition,
        out StructuredConditionError error,
        out string detail)
    {
        ArgumentNullException.ThrowIfNull(operandText);

        condition = null;
        error = StructuredConditionError.None;
        detail = string.Empty;

        operandText = operandText.Trim(' ', '\t');
        if (operandText.Length == 0)
        {
            error = StructuredConditionError.Empty;
            detail = "a condition is required.";
            return false;
        }

        var position = 0;
        if (!TryReadOr(operandText, allowLogical, options, ref position, out var root, out error, out detail))
        {
            return false;
        }

        if (SkipBlanks(operandText, position) != operandText.Length)
        {
            error = StructuredConditionError.Malformed;
            detail = "unexpected text follows the condition.";
            return false;
        }

        error = StructuredConditionError.None;
        detail = string.Empty;
        condition = root;
        return true;
    }

    private static bool TryReadOr(
        string text,
        bool allowLogical,
        ExpressionParserOptions options,
        ref int position,
        out ExpressionNode node,
        out StructuredConditionError error,
        out string detail)
    {
        node = null!;
        error = StructuredConditionError.None;
        detail = string.Empty;

        if (!TryReadAnd(text, allowLogical, options, ref position, out node, out error, out detail))
        {
            return false;
        }

        while (MatchWord(text, SkipBlanks(text, position), "OR", out var word, out var wordEnd))
        {
            if (!allowLogical)
            {
                error = StructuredConditionError.IllegalLogical;
                detail = string.Concat("'", word, "' is not allowed in this condition.");
                return false;
            }

            position = SkipBlanks(text, wordEnd);
            if (position >= text.Length)
            {
                error = StructuredConditionError.Malformed;
                detail = string.Concat("'", word, "' needs a condition on its right.");
                return false;
            }

            if (!TryReadAnd(text, allowLogical, options, ref position, out var right, out error, out detail))
            {
                return false;
            }

            node = ExpressionNode.ForBinaryOperation("OR", node, right);
        }

        return true;
    }

    private static bool TryReadAnd(
        string text,
        bool allowLogical,
        ExpressionParserOptions options,
        ref int position,
        out ExpressionNode node,
        out StructuredConditionError error,
        out string detail)
    {
        node = null!;
        error = StructuredConditionError.None;
        detail = string.Empty;

        if (!TryReadComparison(text, options, ref position, out node, out detail))
        {
            error = StructuredConditionError.Malformed;
            return false;
        }

        while (MatchWord(text, SkipBlanks(text, position), "AND", out var word, out var wordEnd))
        {
            if (!allowLogical)
            {
                error = StructuredConditionError.IllegalLogical;
                detail = string.Concat("'", word, "' is not allowed in this condition.");
                return false;
            }

            position = SkipBlanks(text, wordEnd);
            if (position >= text.Length)
            {
                error = StructuredConditionError.Malformed;
                detail = string.Concat("'", word, "' needs a condition on its right.");
                return false;
            }

            if (!TryReadComparison(text, options, ref position, out var right, out detail))
            {
                error = StructuredConditionError.Malformed;
                return false;
            }

            node = ExpressionNode.ForBinaryOperation("AND", node, right);
        }

        return true;
    }

    private static bool TryReadComparison(
        string text,
        ExpressionParserOptions options,
        ref int position,
        out ExpressionNode node,
        out string detail)
    {
        node = null!;
        detail = string.Empty;

        if (!TryReadTerm(text, options, ref position, out node, out detail))
        {
            return false;
        }

        position = SkipBlanks(text, position);
        if (position >= text.Length)
        {
            return true;
        }

        if (MatchWord(text, position, "AND", out _, out _)
            || MatchWord(text, position, "OR", out _, out _))
        {
            return true;
        }

        var comparison = MatchComparisonOperator(text, position);
        if (comparison is null)
        {
            detail = string.Concat("'", text.Substring(position), "' is not a comparison.");
            return false;
        }

        position = SkipBlanks(text, position + comparison.Length);
        if (!TryReadTerm(text, options, ref position, out var right, out detail))
        {
            return false;
        }

        node = ExpressionNode.ForBinaryOperation(comparison, node, right);
        return true;
    }

    private static bool TryReadTerm(
        string text,
        ExpressionParserOptions options,
        ref int position,
        out ExpressionNode term,
        out string detail)
    {
        term = null!;
        detail = string.Empty;

        position = SkipBlanks(text, position);
        var start = position;
        var scan = ScanTermSlice(text, start);
        position = scan;

        var rawTerm = text.Substring(start, scan - start).TrimEnd(' ', '\t');
        if (rawTerm.Length == 0)
        {
            detail = "a comparison needs two terms.";
            return false;
        }

        return TryParseTermText(rawTerm, options, out term, out detail);
    }

    private static bool TryParseTermText(
        string rawTerm,
        ExpressionParserOptions options,
        out ExpressionNode term,
        out string detail)
    {
        term = null!;
        detail = string.Empty;

        // Memory reference form: (DE), (BC), (HL), (nn), (IX+d), etc.
        if (rawTerm.Length >= 2 && rawTerm[0] == '(' && FindMatchingCloseParen(rawTerm, 0) == rawTerm.Length - 1)
        {
            var inner = rawTerm.Substring(1, rawTerm.Length - 2).Trim(' ', '\t');
            if (inner.Length == 0)
            {
                detail = "memory reference is empty.";
                return false;
            }

            if (!ExpressionSyntax.TryParse(inner, options, out var addressNode, out _, out detail))
            {
                return false;
            }

            term = ExpressionNode.ForMemoryReference(addressNode!);
            return true;
        }

        // Bit-test predicate form: BIT(b, r) or BIT(b, (HL))
        if (rawTerm.Length >= 5
            && EqualsAsciiIgnoreCase(rawTerm[0], 'B')
            && EqualsAsciiIgnoreCase(rawTerm[1], 'I')
            && EqualsAsciiIgnoreCase(rawTerm[2], 'T')
            && rawTerm[3] == '('
            && FindMatchingCloseParen(rawTerm, 3) == rawTerm.Length - 1)
        {
            var inner = rawTerm.Substring(4, rawTerm.Length - 5);
            var comma = FindTopLevelComma(inner);
            if (comma < 0)
            {
                detail = "BIT(...) requires bit and target operands.";
                return false;
            }

            var bitText = inner.Substring(0, comma).Trim(' ', '\t');
            var targetText = inner.Substring(comma + 1).Trim(' ', '\t');
            if (bitText.Length == 0 || targetText.Length == 0)
            {
                detail = "BIT(...) requires bit and target operands.";
                return false;
            }

            if (!ExpressionSyntax.TryParse(bitText, options, out var bitNode, out _, out detail))
            {
                return false;
            }

            if (!TryParseTermText(targetText, options, out var targetNode, out detail))
            {
                return false;
            }

            term = ExpressionNode.ForBitTest(bitNode!, targetNode);
            return true;
        }

        // Pre-decrement / pre-increment operand form: DEC(r), DEC(rr), INC(r), INC(rr)
        if (rawTerm.Length >= 5
            && rawTerm[3] == '('
            && FindMatchingCloseParen(rawTerm, 3) == rawTerm.Length - 1)
        {
            string? modOp = null;
            if (EqualsAsciiIgnoreCase(rawTerm[0], 'D')
                && EqualsAsciiIgnoreCase(rawTerm[1], 'E')
                && EqualsAsciiIgnoreCase(rawTerm[2], 'C'))
            {
                modOp = "DEC";
            }
            else if (EqualsAsciiIgnoreCase(rawTerm[0], 'I')
                && EqualsAsciiIgnoreCase(rawTerm[1], 'N')
                && EqualsAsciiIgnoreCase(rawTerm[2], 'C'))
            {
                modOp = "INC";
            }

            if (modOp is not null)
            {
                var inner = rawTerm.Substring(4, rawTerm.Length - 5).Trim(' ', '\t');
                if (inner.Length == 0)
                {
                    detail = string.Concat(modOp, "(...) requires an operand.");
                    return false;
                }

                if (!TryParseTermText(inner, options, out var targetNode, out detail))
                {
                    return false;
                }

                term = ExpressionNode.ForUnaryOperation(modOp, targetNode);
                return true;
            }
        }

        if (!ExpressionSyntax.TryParse(rawTerm, options, out var exprNode, out _, out detail))
        {
            return false;
        }

        term = exprNode!;
        return true;
    }

    private static int ScanTermSlice(string text, int start)
    {
        var scan = start;
        var expectOperand = true;

        while (scan < text.Length)
        {
            if (expectOperand)
            {
                var next = SkipBlanks(text, scan);
                if (next >= text.Length)
                {
                    break;
                }

                if (IsComparisonOperatorAt(text, next)
                    || MatchWord(text, next, "AND", out _, out _)
                    || MatchWord(text, next, "OR", out _, out _))
                {
                    break;
                }

                scan = next;
                var ch = text[scan];

                // Unary operator
                if (ch == '+' || ch == '-' || ch == '~')
                {
                    scan++;
                    continue;
                }

                // Quoted character literal
                if (ch == '"' || ch == '\'')
                {
                    scan = ScanQuoted(text, scan);
                    expectOperand = false;
                    continue;
                }

                // Parenthesized group or memory reference
                if (ch == '(')
                {
                    scan = ScanBalancedParen(text, scan);
                    expectOperand = false;
                    continue;
                }

                // Atom (number, symbol, $, $NO, BIT(...), etc.)
                var atomStart = scan;
                while (scan < text.Length && !IsTermAtomStop(text, scan))
                {
                    scan++;
                }

                if (scan == atomStart)
                {
                    // Consume single unexpected character so ExpressionSyntax reports a clear error.
                    scan++;
                }
                else if (scan < text.Length && text[scan] == '(')
                {
                    // Function-like form such as BIT(2,B)
                    scan = ScanBalancedParen(text, scan);
                }

                expectOperand = false;
            }
            else
            {
                var next = SkipBlanks(text, scan);
                if (TryMatchBinaryExpressionOperator(text, next, out var opLen))
                {
                    scan = next + opLen;
                    expectOperand = true;
                    continue;
                }

                break;
            }
        }

        return scan;
    }

    private static int ScanQuoted(string text, int start)
    {
        var quote = text[start];
        var pos = start + 1;
        while (pos < text.Length)
        {
            if (text[pos] == quote)
            {
                return pos + 1;
            }

            pos++;
        }

        return pos;
    }

    private static int ScanBalancedParen(string text, int openIndex)
    {
        var depth = 0;
        var quote = '\0';
        var pos = openIndex;
        while (pos < text.Length)
        {
            var ch = text[pos];
            if (quote != '\0')
            {
                if (ch == quote)
                {
                    quote = '\0';
                }

                pos++;
                continue;
            }

            if (ch == '"' || ch == '\'')
            {
                quote = ch;
                pos++;
                continue;
            }

            if (ch == '(')
            {
                depth++;
            }
            else if (ch == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return pos + 1;
                }
            }

            pos++;
        }

        return pos;
    }

    private static int FindMatchingCloseParen(string text, int openIndex)
    {
        var depth = 0;
        var quote = '\0';
        for (var i = openIndex; i < text.Length; i++)
        {
            var ch = text[i];
            if (quote != '\0')
            {
                if (ch == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (ch == '"' || ch == '\'')
            {
                quote = ch;
                continue;
            }

            if (ch == '(')
            {
                depth++;
            }
            else if (ch == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static int FindTopLevelComma(string text)
    {
        var depth = 0;
        var quote = '\0';
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quote != '\0')
            {
                if (ch == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (ch == '"' || ch == '\'')
            {
                quote = ch;
                continue;
            }

            if (ch == '(')
            {
                depth++;
            }
            else if (ch == ')' && depth > 0)
            {
                depth--;
            }
            else if (ch == ',' && depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsTermAtomStop(string text, int index)
    {
        var ch = text[index];
        return IsBlank(ch)
            || ch == '=' || ch == '<' || ch == '>'
            || ch == '+' || ch == '-' || ch == '*' || ch == '/'
            || ch == '&' || ch == '|' || ch == '^' || ch == '~'
            || ch == '(' || ch == ')' || ch == '"' || ch == '\'';
    }

    private static bool TryMatchBinaryExpressionOperator(string text, int index, out int length)
    {
        length = 0;
        if (index >= text.Length)
        {
            return false;
        }

        var ch = text[index];
        if ((ch == '<' && index + 1 < text.Length && text[index + 1] == '<')
            || (ch == '>' && index + 1 < text.Length && text[index + 1] == '>'))
        {
            length = 2;
            return true;
        }

        if (ch == '+' || ch == '-' || ch == '*' || ch == '/' || ch == '&' || ch == '|' || ch == '^')
        {
            length = 1;
            return true;
        }

        return false;
    }

    private static bool IsComparisonOperatorAt(string text, int index)
    {
        if (index >= text.Length)
        {
            return false;
        }

        var ch = text[index];
        if (ch == '=')
        {
            return true;
        }

        if (ch == '<')
        {
            return !(index + 1 < text.Length && text[index + 1] == '<');
        }

        if (ch == '>')
        {
            return !(index + 1 < text.Length && text[index + 1] == '>');
        }

        return false;
    }

    private static string? MatchComparisonOperator(string text, int position)
    {
        if (position < 0 || position >= text.Length || !IsComparisonOperatorAt(text, position))
        {
            return null;
        }

        string? candidate = null;
        if (position + 1 < text.Length)
        {
            var pair = text.Substring(position, 2);
            if (pair == "=<" || pair == "=>")
            {
                return pair;
            }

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

    private static bool MatchWord(string text, int position, string upperWord, out string word, out int wordEnd)
    {
        word = string.Empty;
        wordEnd = position;

        if (position < 0 || position + upperWord.Length > text.Length)
        {
            return false;
        }

        for (var index = 0; index < upperWord.Length; index++)
        {
            var current = text[position + index];
            if (current >= 'a' && current <= 'z')
            {
                current = (char)(current - ('a' - 'A'));
            }

            if (current != upperWord[index])
            {
                return false;
            }
        }

        wordEnd = position + upperWord.Length;
        if (wordEnd < text.Length && IsWordCharacter(text[wordEnd]))
        {
            return false;
        }

        word = text.Substring(position, upperWord.Length);
        return true;
    }

    private static bool EqualsAsciiIgnoreCase(char value, char upper)
    {
        if (value >= 'a' && value <= 'z')
        {
            value = (char)(value - ('a' - 'A'));
        }

        return value == upper;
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

    private static bool IsWordCharacter(char value) =>
        (value >= 'A' && value <= 'Z')
        || (value >= 'a' && value <= 'z')
        || (value >= '0' && value <= '9')
        || value == '_'
        || value == '?'
        || value == '$'
        || value == '.'
        || value == '%'
        || value == ':';
}
