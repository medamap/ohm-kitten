using System.Globalization;

namespace OhmKitten.Syntax.Domain;

internal enum ExpressionSyntaxError
{
    None,
    IllegalExpression,
    MissingClosingParenthesis
}

/// <summary>
/// Pure domain parser for OHM-Z80 numeric expressions shared by
/// <c>ExpressionParser</c> and <c>StructuredConditionSyntax</c>.
/// Preserves literal spellings (OHM-0007), enforces InvariantCulture (design §5.1),
/// respects Y/% switches (OHM-0008), accepts 1-character ASCII literals,
/// unary signs, suffixed/prefixed hex/binary literals, and <c>$NO</c>.
/// Multi-character literals (2+ chars) remain rejected because their semantics
/// are not established by the canonical manual transcription.
/// </summary>
internal static class ExpressionSyntax
{
    public static bool TryParse(
        string expressionText,
        ExpressionParserOptions options,
        out ExpressionNode? node,
        out ExpressionSyntaxError error,
        out string detail)
    {
        ArgumentNullException.ThrowIfNull(expressionText);

        node = null;
        error = ExpressionSyntaxError.None;
        detail = string.Empty;

        var trimmed = expressionText.Trim(' ', '\t');
        if (trimmed.Length == 0)
        {
            error = ExpressionSyntaxError.IllegalExpression;
            detail = "expression is empty.";
            return false;
        }

        var state = new ParserState(trimmed, options);
        var parsed = state.ParseExpression(minPrecedence: 1);
        if (parsed is null)
        {
            error = state.Error;
            detail = state.Detail;
            return false;
        }

        state.SkipWhitespace();
        if (!state.IsAtEnd)
        {
            error = ExpressionSyntaxError.IllegalExpression;
            detail = string.Concat("unexpected token at '", state.Remaining(), "'.");
            return false;
        }

        node = parsed;
        return true;
    }

    private sealed class ParserState
    {
        private readonly string _text;
        private readonly ExpressionParserOptions _options;
        private int _pos;

        public ParserState(string text, ExpressionParserOptions options)
        {
            _text = text;
            _options = options;
        }

        public ExpressionSyntaxError Error { get; private set; }

        public string Detail { get; private set; } = string.Empty;

        public bool IsAtEnd => _pos >= _text.Length;

        public string Remaining() => _pos < _text.Length ? _text[_pos..] : string.Empty;

        public void SetError(ExpressionSyntaxError error, string detail)
        {
            if (Error == ExpressionSyntaxError.None)
            {
                Error = error;
                Detail = detail;
            }
        }

        public void SkipWhitespace()
        {
            while (_pos < _text.Length && (_text[_pos] == ' ' || _text[_pos] == '\t'))
            {
                _pos++;
            }
        }

        public ExpressionNode? ParseExpression(int minPrecedence)
        {
            var left = ParseUnary();
            if (left is null)
            {
                return null;
            }

            while (true)
            {
                SkipWhitespace();
                if (!TryPeekBinaryOperator(out var op, out var tokenLength))
                {
                    break;
                }

                var precedence = op.GetRank(_options.MultiplicativePrecedence);
                if (precedence < minPrecedence)
                {
                    break;
                }

                _pos += tokenLength;
                var right = ParseExpression(precedence + 1);
                if (right is null)
                {
                    return null;
                }

                left = ExpressionNode.ForBinaryOperation(op.Token, left, right);
            }

            return left;
        }

        private ExpressionNode? ParseUnary()
        {
            SkipWhitespace();
            if (IsAtEnd)
            {
                SetError(ExpressionSyntaxError.IllegalExpression, "unexpected end of expression.");
                return null;
            }

            var current = _text[_pos];
            if (current == '+' || current == '-' || current == '~')
            {
                var token = current == '+' ? "+" : current == '-' ? "-" : "~";
                _pos++;
                var operand = ParseUnary();
                return operand is null ? null : ExpressionNode.ForUnaryOperation(token, operand);
            }

            return ParsePrimary();
        }

        private ExpressionNode? ParsePrimary()
        {
            SkipWhitespace();
            if (IsAtEnd)
            {
                SetError(ExpressionSyntaxError.IllegalExpression, "unexpected end of expression.");
                return null;
            }

            var current = _text[_pos];
            if (current == '(')
            {
                _pos++;
                var inner = ParseExpression(minPrecedence: 1);
                if (inner is null)
                {
                    return null;
                }

                SkipWhitespace();
                if (IsAtEnd || _text[_pos] != ')')
                {
                    SetError(ExpressionSyntaxError.MissingClosingParenthesis, "Missing [)]");
                    return null;
                }

                _pos++;
                return inner;
            }

            if (current == '\'' || current == '"')
            {
                return ParseCharLiteral(current);
            }

            if (current == '$')
            {
                return ParseDollarToken();
            }

            if (current == '%')
            {
                return ParsePercentToken();
            }

            if (IsAsciiDigit(current))
            {
                return ParseNumberStartingWithDigit();
            }

            if (IsSymbolStart(current))
            {
                return ParseSymbol();
            }

            SetError(ExpressionSyntaxError.IllegalExpression, string.Concat("unexpected character '", current, "'."));
            return null;
        }

        private ExpressionNode? ParseCharLiteral(char quote)
        {
            var start = _pos;
            _pos++; // skip opening quote
            if (_pos >= _text.Length)
            {
                SetError(ExpressionSyntaxError.IllegalExpression, "unterminated character literal.");
                return null;
            }

            var ch = _text[_pos++];
            if (ch == quote || _pos >= _text.Length || _text[_pos] != quote)
            {
                SetError(ExpressionSyntaxError.IllegalExpression, "character literal must contain exactly one character.");
                return null;
            }

            _pos++; // skip closing quote
            var raw = _text.Substring(start, _pos - start);
            return ExpressionNode.ForNumericLiteral(new NumericLiteral((uint)ch, raw));
        }

        private ExpressionNode? ParseDollarToken()
        {
            var start = _pos;
            // "$$" escape prefix for global symbol
            if (_pos + 1 < _text.Length && _text[_pos + 1] == '$')
            {
                _pos += 2;
                while (_pos < _text.Length && IsSymbolPart(_text[_pos]))
                {
                    _pos++;
                }

                var escaped = _text.Substring(start, _pos - start);
                if (escaped.Length == 2)
                {
                    SetError(ExpressionSyntaxError.IllegalExpression, "bare '$$' is not a valid symbol.");
                    return null;
                }

                return ExpressionNode.ForSymbolReference(escaped);
            }

            // "$NO" (ASCII case-insensitive) is the current source line number (manual ■数値).
            if (_pos + 2 < _text.Length
                && EqualsAsciiIgnoreCase(_text[_pos + 1], 'N')
                && EqualsAsciiIgnoreCase(_text[_pos + 2], 'O')
                && (_pos + 3 == _text.Length || !IsSymbolPart(_text[_pos + 3])))
            {
                _pos += 3;
                return ExpressionNode.LineNumber;
            }

            // "$<hex>" numeric literal if followed by hex digit and not followed by non-hex identifier char
            if (_pos + 1 < _text.Length && IsHexDigit(_text[_pos + 1]))
            {
                var scan = _pos + 1;
                while (scan < _text.Length && IsHexDigit(_text[scan]))
                {
                    scan++;
                }

                if (scan == _text.Length || !IsSymbolPart(_text[scan]))
                {
                    var digits = _text.Substring(_pos + 1, scan - (_pos + 1));
                    if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
                    {
                        SetError(ExpressionSyntaxError.IllegalExpression, string.Concat("hex literal '$", digits, "' overflows 32-bit unsigned range."));
                        return null;
                    }

                    var raw = _text.Substring(start, scan - start);
                    _pos = scan;
                    return ExpressionNode.ForNumericLiteral(new NumericLiteral(value, raw));
                }
            }

            // Lone '$' is current location counter
            _pos++;
            return ExpressionNode.CurrentLocation;
        }

        private ExpressionNode? ParsePercentToken()
        {
            var start = _pos;
            if (_options.AllowPercentLeadingSymbols)
            {
                _pos++;
                while (_pos < _text.Length && IsSymbolPart(_text[_pos]))
                {
                    _pos++;
                }

                var sym = _text.Substring(start, _pos - start);
                if (sym.Length == 1)
                {
                    SetError(ExpressionSyntaxError.IllegalExpression, "bare '%' is invalid.");
                    return null;
                }

                return ExpressionNode.ForSymbolReference(sym);
            }

            // Binary literal %0101...
            var scan = _pos + 1;
            while (scan < _text.Length && (_text[scan] == '0' || _text[scan] == '1'))
            {
                scan++;
            }

            if (scan == _pos + 1 || (scan < _text.Length && IsSymbolPart(_text[scan])))
            {
                SetError(ExpressionSyntaxError.IllegalExpression, "invalid binary literal.");
                return null;
            }

            var digits = _text.Substring(_pos + 1, scan - (_pos + 1));
            if (digits.Length > 32)
            {
                SetError(ExpressionSyntaxError.IllegalExpression, "binary literal overflows 32-bit unsigned range.");
                return null;
            }

            uint value = 0;
            for (var i = 0; i < digits.Length; i++)
            {
                value = (value << 1) | (uint)(digits[i] - '0');
            }

            var raw = _text.Substring(start, scan - start);
            _pos = scan;
            return ExpressionNode.ForNumericLiteral(new NumericLiteral(value, raw));
        }

        private ExpressionNode? ParseNumberStartingWithDigit()
        {
            var start = _pos;
            while (_pos < _text.Length && IsAlphaNumeric(_text[_pos]))
            {
                _pos++;
            }

            var raw = _text.Substring(start, _pos - start);

            // 0x / 0X prefix
            if (raw.Length > 2 && raw[0] == '0' && (raw[1] == 'x' || raw[1] == 'X'))
            {
                var hex = raw[2..];
                if (uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hexVal))
                {
                    return ExpressionNode.ForNumericLiteral(new NumericLiteral(hexVal, raw));
                }

                SetError(ExpressionSyntaxError.IllegalExpression, string.Concat("invalid hex literal '", raw, "'."));
                return null;
            }

            // Suffix H / h (hex)
            var last = raw[^1];
            if (last == 'H' || last == 'h')
            {
                var hex = raw[..^1];
                if (hex.Length > 0 && uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hexVal))
                {
                    return ExpressionNode.ForNumericLiteral(new NumericLiteral(hexVal, raw));
                }

                SetError(ExpressionSyntaxError.IllegalExpression, string.Concat("invalid hex literal '", raw, "'."));
                return null;
            }

            // Suffix B / b (binary)
            if (last == 'B' || last == 'b')
            {
                var bits = raw[..^1];
                if (bits.Length > 0 && bits.Length <= 32 && TryParseBinary(bits, out var binVal))
                {
                    return ExpressionNode.ForNumericLiteral(new NumericLiteral(binVal, raw));
                }

                SetError(ExpressionSyntaxError.IllegalExpression, string.Concat("invalid binary literal '", raw, "'."));
                return null;
            }

            // Plain decimal
            if (uint.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var decVal))
            {
                return ExpressionNode.ForNumericLiteral(new NumericLiteral(decVal, raw));
            }

            if (IsAllAsciiDigits(raw))
            {
                SetError(ExpressionSyntaxError.IllegalExpression, string.Concat("the number '", raw, "' is out of range."));
                return null;
            }

            SetError(ExpressionSyntaxError.IllegalExpression, string.Concat("invalid numeric literal '", raw, "'."));
            return null;
        }

        private ExpressionNode ParseSymbol()
        {
            var start = _pos;
            _pos++;
            while (_pos < _text.Length && IsSymbolPart(_text[_pos]))
            {
                _pos++;
            }

            if (_pos + 2 < _text.Length && _text[_pos] == ':' && _text[_pos + 1] == ':'
                && IsSymbolStart(_text[_pos + 2]))
            {
                _pos += 3;
                while (_pos < _text.Length && IsSymbolPart(_text[_pos]))
                {
                    _pos++;
                }
            }

            return ExpressionNode.ForSymbolReference(_text.Substring(start, _pos - start));
        }

        private bool TryPeekBinaryOperator(out ExpressionOperator op, out int tokenLength)
        {
            if (_pos + 1 < _text.Length)
            {
                var two = _text.Substring(_pos, 2);
                if (ExpressionOperators.TryFind(two, ExpressionOperatorArity.Binary, out op))
                {
                    tokenLength = 2;
                    return true;
                }
            }

            if (_pos < _text.Length)
            {
                var one = _text.Substring(_pos, 1);
                if (ExpressionOperators.TryFind(one, ExpressionOperatorArity.Binary, out op))
                {
                    tokenLength = 1;
                    return true;
                }
            }

            op = default;
            tokenLength = 0;
            return false;
        }

        private static bool TryParseBinary(string bits, out uint value)
        {
            value = 0;
            for (var i = 0; i < bits.Length; i++)
            {
                var ch = bits[i];
                if (ch != '0' && ch != '1')
                {
                    value = 0;
                    return false;
                }

                value = (value << 1) | (uint)(ch - '0');
            }

            return true;
        }

        private static bool IsAllAsciiDigits(string text)
        {
            for (var i = 0; i < text.Length; i++)
            {
                if (!IsAsciiDigit(text[i]))
                {
                    return false;
                }
            }

            return text.Length > 0;
        }

        private static bool EqualsAsciiIgnoreCase(char value, char upper)
        {
            if (value >= 'a' && value <= 'z')
            {
                value = (char)(value - ('a' - 'A'));
            }

            return value == upper;
        }

        private static bool IsAsciiDigit(char ch) => ch >= '0' && ch <= '9';

        private static bool IsAsciiLetter(char ch) =>
            (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z');

        private static bool IsAlphaNumeric(char ch) => IsAsciiLetter(ch) || IsAsciiDigit(ch);

        private static bool IsHexDigit(char ch) =>
            IsAsciiDigit(ch) || (ch >= 'A' && ch <= 'F') || (ch >= 'a' && ch <= 'f');

        private static bool IsExpressionOperatorChar(char ch) =>
            ch == '&' || ch == '|' || ch == '^' || ch == '~';

        private static bool IsSymbolStart(char ch) =>
            !LineSymbolSyntax.IsForbiddenHeadCharacter(ch, allowPercentLeadingSymbols: false)
            && !IsExpressionOperatorChar(ch);

        private static bool IsSymbolPart(char ch) =>
            !LineSymbolSyntax.IsForbiddenBodyCharacter(ch)
            && !IsExpressionOperatorChar(ch)
            && ch != '"'
            && ch != '\'';
    }
}
