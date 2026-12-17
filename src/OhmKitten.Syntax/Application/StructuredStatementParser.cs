using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class StructuredStatementParser : IStructuredStatementParser
{
    private const string StructuredCode = "OHM-STR-002";
    private const string MissingThenMessage = "Missing THEN";
    private const string MissingBraceMessage = "Missing left brace";
    private const string IllegalExpressionCode = "OHM-SYN-004";
    private const string IllegalExpressionMessage = "Illegal expression";
    private const string IllegalOrAndCode = "OHM-SYN-008";
    private const string IllegalOrAndMessage = "Illegal OR/AND";

    public bool TryParse(
        LineNode line,
        int statementIndex,
        out StructuredStatementParseResult? result) =>
        TryParse(line, statementIndex, new ExpressionParserOptions(), out result);

    public bool TryParse(
        LineNode line,
        int statementIndex,
        ExpressionParserOptions expressionOptions,
        out StructuredStatementParseResult? result)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (statementIndex < 0 || statementIndex >= line.Statements.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(statementIndex), "The statement index must address one statement of the line.");
        }

        result = null;

        var statement = line.Statements[statementIndex];
        var head = HeadToken(statement.Text);
        if (!StructuredMnemonic.TryParseHead(head, out var parsed))
        {
            return false;
        }

        var operand = OperandRegion(statement.Text);
        var location = new SourceLocation(line.Location.SourceName, line.Location.Line, statement.Column);
        var diagnostics = new List<Diagnostic>();
        var following = statementIndex + 1 < line.Statements.Count;
        var trailingColon = !following && HasTrailingLoneColon(line, statementIndex);

        StructuredStatementNode node = parsed switch
        {
            StructuredHead.If => ParseIf(head, operand, following, trailingColon, expressionOptions, location, diagnostics),
            StructuredHead.ElseIf => ParseElseIf(head, operand, following, trailingColon, expressionOptions, location, diagnostics),
            StructuredHead.Else => ParseElse(head, operand, following),
            StructuredHead.While => ParseLoop(head, operand, StructuredStatementKind.WhileLoop, expressionOptions, location, diagnostics),
            StructuredHead.Until => ParseLoop(head, operand, StructuredStatementKind.UntilLoop, expressionOptions, location, diagnostics),
            StructuredHead.Do => ParseDo(head, operand, expressionOptions, location, diagnostics),
            StructuredHead.Exit => StructuredStatementNode.FromParts(StructuredStatementKind.Exit, head, null, operand),
            StructuredHead.EndIf => StructuredStatementNode.FromParts(StructuredStatementKind.EndIf, head, null, operand),
            StructuredHead.OpenBrace => StructuredStatementNode.FromParts(StructuredStatementKind.OpenBrace, head, null, operand),
            _ => ParseCloseBrace(head, operand, expressionOptions, location, diagnostics)
        };

        result = StructuredStatementParseResult.FromNode(node, diagnostics);
        return true;
    }

    private static StructuredStatementNode ParseIf(
        string head,
        string operand,
        bool following,
        bool trailingColon,
        ExpressionParserOptions expressionOptions,
        SourceLocation location,
        List<Diagnostic> diagnostics)
    {
        if (SplitThen(operand, out var conditionText, out var afterThen))
        {
            var condition = ParseCondition(conditionText, allowLogical: true, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
            var kind = afterThen.Length > 0 ? StructuredStatementKind.IfLine : StructuredStatementKind.IfBlock;
            return StructuredStatementNode.FromParts(kind, head, condition, operand);
        }

        if (trailingColon)
        {
            var condition = ParseCondition(operand, allowLogical: true, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
            return StructuredStatementNode.FromParts(StructuredStatementKind.IfBlock, head, condition, operand);
        }

        if (following)
        {
            var condition = ParseCondition(operand, allowLogical: false, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
            return StructuredStatementNode.FromParts(StructuredStatementKind.IfLine, head, condition, operand);
        }

        if (TrySplitSingleLineConditionAndBody(operand, out var inlineCondition))
        {
            var condition = ParseCondition(inlineCondition, allowLogical: false, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
            return StructuredStatementNode.FromParts(StructuredStatementKind.IfLine, head, condition, operand);
        }

        diagnostics.Add(new Diagnostic(
            Code(StructuredCode),
            location,
            string.Concat(MissingThenMessage, ": the IF statement has neither THEN nor a same-line body.")));
        return StructuredStatementNode.FromParts(StructuredStatementKind.IfBlock, head, null, operand);
    }

    private static bool TrySplitSingleLineConditionAndBody(string operand, out string conditionToken)
    {
        conditionToken = string.Empty;

        var pos = 0;
        while (pos < operand.Length && !IsBlank(operand[pos]))
        {
            pos++;
        }

        if (pos == 0 || pos >= operand.Length)
        {
            return false;
        }

        var first = operand.Substring(0, pos);
        // Reject comparison expressions like `A=8` or tokens with comparison operators.
        for (var i = 0; i < first.Length; i++)
        {
            if (first[i] == '=' || first[i] == '<' || first[i] == '>')
            {
                return false;
            }
        }

        if (!LineSymbolSyntax.TryValidate(first, allowPercentLeadingSymbols: false, out _))
        {
            return false;
        }

        while (pos < operand.Length && IsBlank(operand[pos]))
        {
            pos++;
        }

        if (pos >= operand.Length)
        {
            return false;
        }

        var nextEnd = pos;
        while (nextEnd < operand.Length && !IsBlank(operand[nextEnd]))
        {
            nextEnd++;
        }

        var nextToken = operand.Substring(pos, nextEnd - pos);
        if (nextToken.Length == 0
            || nextToken[0] == '=' || nextToken[0] == '<' || nextToken[0] == '>'
            || string.Equals(nextToken, "AND", StringComparison.OrdinalIgnoreCase)
            || string.Equals(nextToken, "OR", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        conditionToken = first;
        return true;
    }

    private static StructuredStatementNode ParseElseIf(
        string head,
        string operand,
        bool following,
        bool trailingColon,
        ExpressionParserOptions expressionOptions,
        SourceLocation location,
        List<Diagnostic> diagnostics)
    {
        if (SplitThen(operand, out var conditionText, out var afterThen))
        {
            if (conditionText.Length == 0)
            {
                var bareKind = afterThen.Length > 0 ? StructuredStatementKind.ElseLine : StructuredStatementKind.Else;
                return StructuredStatementNode.FromParts(bareKind, head, null, operand);
            }

            var condition = ParseCondition(conditionText, allowLogical: true, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
            var kind = afterThen.Length > 0 ? StructuredStatementKind.ElseIfLine : StructuredStatementKind.ElseIfBlock;
            return StructuredStatementNode.FromParts(kind, head, condition, operand);
        }

        if (trailingColon)
        {
            if (operand.Length == 0)
            {
                return StructuredStatementNode.FromParts(StructuredStatementKind.Else, head, null, operand);
            }

            var condition = ParseCondition(operand, allowLogical: true, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
            return StructuredStatementNode.FromParts(StructuredStatementKind.ElseIfBlock, head, condition, operand);
        }

        if (following)
        {
            if (operand.Length == 0)
            {
                return StructuredStatementNode.FromParts(StructuredStatementKind.ElseLine, head, null, operand);
            }

            var condition = ParseCondition(operand, allowLogical: false, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
            return StructuredStatementNode.FromParts(StructuredStatementKind.ElseIfLine, head, condition, operand);
        }

        if (operand.Length == 0)
        {
            return StructuredStatementNode.FromParts(StructuredStatementKind.Else, head, null, operand);
        }

        diagnostics.Add(new Diagnostic(
            Code(StructuredCode),
            location,
            string.Concat(MissingThenMessage, ": the EF statement has neither THEN nor a same-line body.")));
        return StructuredStatementNode.FromParts(StructuredStatementKind.ElseIfBlock, head, null, operand);
    }

    private static StructuredStatementNode ParseElse(string head, string operand, bool following)
    {
        var kind = following || operand.Length > 0
            ? StructuredStatementKind.ElseLine
            : StructuredStatementKind.Else;
        return StructuredStatementNode.FromParts(kind, head, null, operand);
    }

    private static StructuredStatementNode ParseCloseBrace(
        string head,
        string operand,
        ExpressionParserOptions expressionOptions,
        SourceLocation location,
        List<Diagnostic> diagnostics)
    {
        if (operand.Length > 0)
        {
            var trailingHead = HeadToken(operand);
            if (StructuredMnemonic.TryParseHead(trailingHead, out var trailingKind)
                && (trailingKind == StructuredHead.While || trailingKind == StructuredHead.Until))
            {
                var conditionText = OperandRegion(operand);
                var condition = ParseCondition(conditionText, allowLogical: true, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
                return StructuredStatementNode.FromParts(StructuredStatementKind.CloseBrace, head, condition, operand);
            }
        }

        return StructuredStatementNode.FromParts(StructuredStatementKind.CloseBrace, head, null, operand);
    }

    private static StructuredStatementNode ParseLoop(
        string head,
        string operand,
        StructuredStatementKind kind,
        ExpressionParserOptions expressionOptions,
        SourceLocation location,
        List<Diagnostic> diagnostics)
    {
        if (!StripTrailingBrace(operand, out var conditionText))
        {
            diagnostics.Add(new Diagnostic(
                Code(StructuredCode),
                location,
                string.Concat(
                    MissingBraceMessage,
                    ": the ",
                    StructuredMnemonic.CanonicalName(kind == StructuredStatementKind.WhileLoop ? StructuredHead.While : StructuredHead.Until),
                    " statement needs '{'.")));
            return StructuredStatementNode.FromParts(kind, head, null, operand);
        }

        var condition = ParseCondition(conditionText, allowLogical: true, expressionOptions, location, diagnostics, IllegalOrAndCode, IllegalOrAndMessage);
        return StructuredStatementNode.FromParts(kind, head, condition, operand);
    }

    private static StructuredStatementNode ParseDo(
        string head,
        string operand,
        ExpressionParserOptions expressionOptions,
        SourceLocation location,
        List<Diagnostic> diagnostics)
    {
        if (!StripTrailingBrace(operand, out var countText))
        {
            diagnostics.Add(new Diagnostic(
                Code(StructuredCode),
                location,
                string.Concat(MissingBraceMessage, ": the DO statement needs '{'.")));
            return StructuredStatementNode.FromParts(StructuredStatementKind.DoLoop, head, null, operand);
        }

        if (countText.Length == 0)
        {
            return StructuredStatementNode.FromParts(StructuredStatementKind.DoLoop, head, null, operand);
        }

        var commaIndex = FindTopLevelComma(countText);
        if (commaIndex >= 0)
        {
            var targetText = countText.Substring(0, commaIndex).Trim(' ', '\t');
            var initText = countText.Substring(commaIndex + 1).Trim(' ', '\t');
            if (targetText.Length == 0 || initText.Length == 0)
            {
                diagnostics.Add(new Diagnostic(
                    Code(IllegalExpressionCode),
                    location,
                    string.Concat(IllegalExpressionMessage, ": DO counter specification is incomplete.")));
                return StructuredStatementNode.FromParts(StructuredStatementKind.DoLoop, head, null, operand);
            }

            var exprParser = new ExpressionParser();
            var initParsed = exprParser.Parse(initText, expressionOptions, location);
            if (!initParsed.Success)
            {
                foreach (var d in initParsed.Diagnostics)
                {
                    diagnostics.Add(d);
                }

                return StructuredStatementNode.FromParts(StructuredStatementKind.DoLoop, head, null, operand);
            }

            return StructuredStatementNode.FromParts(StructuredStatementKind.DoLoop, head, initParsed.Node, operand);
        }

        var count = ParseCondition(countText, allowLogical: false, expressionOptions, location, diagnostics, IllegalExpressionCode, IllegalExpressionMessage);
        return StructuredStatementNode.FromParts(StructuredStatementKind.DoLoop, head, count, operand);
    }

    private static ExpressionNode? ParseCondition(
        string conditionText,
        bool allowLogical,
        ExpressionParserOptions expressionOptions,
        SourceLocation location,
        List<Diagnostic> diagnostics,
        string illegalLogicalCode,
        string illegalLogicalMessage)
    {
        if (!StructuredConditionSyntax.TryParseCondition(
            conditionText,
            allowLogical,
            expressionOptions,
            out var condition,
            out var error,
            out var detail))
        {
            if (error == StructuredConditionError.IllegalLogical)
            {
                diagnostics.Add(new Diagnostic(
                    Code(illegalLogicalCode),
                    location,
                    string.Concat(illegalLogicalMessage, ": ", detail)));
            }
            else
            {
                diagnostics.Add(new Diagnostic(
                    Code(IllegalExpressionCode),
                    location,
                    string.Concat(IllegalExpressionMessage, ": ", detail)));
            }

            return null;
        }

        return condition;
    }

    private static bool SplitThen(string operand, out string conditionText, out string afterThen)
    {
        conditionText = string.Empty;
        afterThen = string.Empty;

        var quote = '\0';
        for (var index = 0; index + 4 <= operand.Length; index++)
        {
            var ch = operand[index];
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

            if (IsThenAt(operand, index))
            {
                conditionText = operand.Substring(0, index).TrimEnd(' ', '\t');
                afterThen = operand.Substring(index + 4).Trim(' ', '\t');
                return true;
            }
        }

        return false;
    }

    private static bool IsThenAt(string operand, int index)
    {
        if (index > 0 && !IsBlank(operand[index - 1]))
        {
            return false;
        }

        if (!EqualsAsciiIgnoreCase(operand[index], 'T')
            || !EqualsAsciiIgnoreCase(operand[index + 1], 'H')
            || !EqualsAsciiIgnoreCase(operand[index + 2], 'E')
            || !EqualsAsciiIgnoreCase(operand[index + 3], 'N'))
        {
            return false;
        }

        return index + 4 >= operand.Length || !IsWordCharacter(operand[index + 4]);
    }

    private static bool StripTrailingBrace(string operand, out string conditionText)
    {
        conditionText = string.Empty;

        if (operand.Length == 0 || (operand[operand.Length - 1] != '{' && operand[operand.Length - 1] != '['))
        {
            return false;
        }

        conditionText = operand.Substring(0, operand.Length - 1).TrimEnd(' ', '\t');
        return true;
    }

    private static bool HasTrailingLoneColon(LineNode line, int statementIndex)
    {
        var statement = line.Statements[statementIndex];
        var original = line.OriginalText;
        var pos = statement.Column - 1 + statement.Text.Length;
        if (pos < 0 || pos >= original.Length)
        {
            return false;
        }

        while (pos < original.Length && IsBlank(original[pos]))
        {
            pos++;
        }

        if (pos >= original.Length || original[pos] != ':')
        {
            return false;
        }

        if (pos + 1 < original.Length && original[pos + 1] == ':')
        {
            return false;
        }

        return true;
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

    private static string HeadToken(string text)
    {
        var length = 0;
        while (length < text.Length && !IsBlank(text[length]))
        {
            length++;
        }

        return text.Substring(0, length);
    }

    private static string OperandRegion(string text)
    {
        var position = 0;
        while (position < text.Length && !IsBlank(text[position]))
        {
            position++;
        }

        while (position < text.Length && IsBlank(text[position]))
        {
            position++;
        }

        return text.Substring(position).TrimEnd(' ', '\t');
    }

    private static bool EqualsAsciiIgnoreCase(char value, char upper)
    {
        if (value >= 'a' && value <= 'z')
        {
            value = (char)(value - ('a' - 'A'));
        }

        return value == upper;
    }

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

    private static bool IsBlank(char value) => value == ' ' || value == '\t';

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }
}
