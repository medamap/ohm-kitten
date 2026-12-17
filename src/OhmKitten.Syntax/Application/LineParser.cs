using System.Globalization;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class LineParser : ILineParser
{
    private const string TooLongLineCode = "OHM-SYN-006";
    private const string TooLongLineMessage = "Too long line!";
    private const string MultiStatementCode = "OHM-SYN-007";
    private const string MultiStatementMessage = "Multi S. error";
    private const string IllegalSymbolCode = "OHM-SYN-002";
    private const string IllegalSymbolMessage = "Illegal symbol";

    public LineParseResult Parse(string text, string sourceName, int lineNumber, LineParserOptions options)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("A source name must not be empty.", nameof(sourceName));
        }

        if (lineNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lineNumber), "Source lines are one-based.");
        }

        // Tolerate one CRLF carriage return; the logical line keeps no terminators.
        var line = text.Length != 0 && text[text.Length - 1] == '\r'
            ? text.Substring(0, text.Length - 1)
            : text;

        var location = new SourceLocation(sourceName, lineNumber, 1);
        var diagnostics = new List<Diagnostic>();

        if (line.Length > LineLimits.OriginalMaxLineLength)
        {
            diagnostics.Add(new Diagnostic(
                Code(TooLongLineCode),
                new SourceLocation(sourceName, lineNumber, LineLimits.OriginalMaxLineLength + 1),
                string.Concat(
                    TooLongLineMessage,
                    ": the line holds ",
                    line.Length.ToString(CultureInfo.InvariantCulture),
                    " characters, past the ",
                    LineLimits.OriginalMaxLineLength.ToString(CultureInfo.InvariantCulture),
                    "-character compatibility limit.")));
        }

        var scanner = new Scanner(line);
        var symbol = scanner.ReadHeadSymbol();
        if (symbol is not null && !LineSymbolSyntax.TryValidate(symbol, options.AllowPercentLeadingSymbols, out var detail))
        {
            diagnostics.Add(new Diagnostic(
                Code(IllegalSymbolCode),
                new SourceLocation(sourceName, lineNumber, 1),
                string.Concat(IllegalSymbolMessage, ": ", detail)));
        }

        var statements = scanner.ReadStatements();
        if (statements.Count > 1 && !options.AllowMultiStatement)
        {
            diagnostics.Add(new Diagnostic(
                Code(MultiStatementCode),
                new SourceLocation(sourceName, lineNumber, statements[1].Column),
                string.Concat(
                    MultiStatementMessage,
                    ": the line holds ",
                    statements.Count.ToString(CultureInfo.InvariantCulture),
                    " statements while multi-statement lines are refused.")));
        }

        return LineParseResult.FromLine(
            LineNode.FromParts(symbol, statements, scanner.Comment, location, line),
            diagnostics);
    }

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }

    private static bool IsBlank(char value) => value == ' ' || value == '\t';

    private static bool IsTrivia(char value) => IsBlank(value) || value == '\r' || value == '\n';

    private sealed class Scanner
    {
        private readonly string _line;
        private int _position;

        internal Scanner(string line)
        {
            _line = line;
            _position = 0;
        }

        internal string? Comment { get; private set; }

        internal string? ReadHeadSymbol()
        {
            if (_position >= _line.Length || IsBlank(_line[_position]) || _line[_position] == ';')
            {
                return null;
            }

            // Provisional: a line-head symbol requires a lone-colon terminator
            // (both canonical examples write `LABEL: ...`). A head token that
            // ends on blank, semicolon, or end of line is not a symbol, and the
            // whole line from column one stays the statements region, so that
            // unindented statements, $-commands, and bare words keep parsing
            // as statements instead of splitting into a false symbol.
            var start = _position;
            while (_position < _line.Length)
            {
                var current = _line[_position];
                if (IsTrivia(current) || current == ';')
                {
                    if (IsBlank(current) && _position > start && _line[start] != '$')
                    {
                        var candidate = _line.Substring(start, _position - start);
                        if (!IsBareBlockDelimiter(candidate)
                            && !IsColonlessDefinitionDirective(candidate)
                            && FollowsColonlessDefinitionDirective(_position))
                        {
                            return candidate;
                        }
                    }

                    _position = start;
                    return null;
                }

                if (current == ':')
                {
                    if (ColonRunLength(_position) != 1)
                    {
                        _position += ColonRunLength(_position);
                        continue;
                    }

                    if (_position == start)
                    {
                        // A leading lone colon is a separator, not a symbol.
                        _position++;
                        return null;
                    }

                    var symbol = _line.Substring(start, _position - start);
                    _position++;
                    return symbol;
                }

                _position++;
            }

            _position = start;
            return null;
        }

        internal IReadOnlyList<StatementNode> ReadStatements()
        {
            var statements = new List<StatementNode>();
            var segmentStart = _position;
            var quote = '\0';
            var position = _position;

            while (position < _line.Length)
            {
                var current = _line[position];
                if (quote != '\0')
                {
                    if (current == quote)
                    {
                        if (position + 1 < _line.Length && _line[position + 1] == quote)
                        {
                            position += 2;
                            continue;
                        }

                        quote = '\0';
                    }

                    position++;
                    continue;
                }

                if (current == '"' || current == '\'')
                {
                    quote = current;
                    position++;
                    continue;
                }

                if (current == ';')
                {
                    AddSegment(statements, segmentStart, position);
                    Comment = _line.Substring(position + 1);
                    position = _line.Length;
                    _position = position;
                    break;
                }

                if (current == ':')
                {
                    if (ColonRunLength(position) == 1)
                    {
                        AddSegment(statements, segmentStart, position);
                        position++;
                        segmentStart = position;
                        continue;
                    }

                    position += ColonRunLength(position);
                    continue;
                }

                position++;
            }

            if (Comment is null)
            {
                AddSegment(statements, segmentStart, position);
                _position = position;
            }

            return statements;
        }

        private int ColonRunLength(int position)
        {
            var length = 0;
            while (position + length < _line.Length && _line[position + length] == ':')
            {
                length++;
            }

            return length;
        }

        private bool FollowsColonlessDefinitionDirective(int blankPosition)
        {
            var scan = blankPosition;
            while (scan < _line.Length && IsBlank(_line[scan]))
            {
                scan++;
            }

            if (scan >= _line.Length)
            {
                return false;
            }

            var tokenStart = scan;
            while (scan < _line.Length && !IsTrivia(_line[scan]) && _line[scan] != ':' && _line[scan] != ';')
            {
                scan++;
            }

            if (scan == tokenStart)
            {
                return false;
            }

            return IsColonlessDefinitionDirective(_line.Substring(tokenStart, scan - tokenStart));
        }

        private static bool IsBareBlockDelimiter(string token) =>
            token.Length == 1 && (token[0] == '[' || token[0] == ']' || token[0] == '{' || token[0] == '}');

        private static bool IsColonlessDefinitionDirective(string token) =>
            string.Equals(token, "EQU", StringComparison.OrdinalIgnoreCase)
            || string.Equals(token, "ASET", StringComparison.OrdinalIgnoreCase)
            || string.Equals(token, "DB", StringComparison.OrdinalIgnoreCase)
            || string.Equals(token, "DM", StringComparison.OrdinalIgnoreCase)
            || string.Equals(token, "DW", StringComparison.OrdinalIgnoreCase)
            || string.Equals(token, "DS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(token, "MACRO", StringComparison.OrdinalIgnoreCase);

        private void AddSegment(List<StatementNode> statements, int start, int end)
        {
            var contentStart = start;
            while (contentStart < end && IsTrivia(_line[contentStart]))
            {
                contentStart++;
            }

            var contentEnd = end;
            while (contentEnd > contentStart && IsTrivia(_line[contentEnd - 1]))
            {
                contentEnd--;
            }

            if (contentEnd == contentStart)
            {
                return;
            }

            statements.Add(StatementNode.FromText(
                _line.Substring(contentStart, contentEnd - contentStart),
                contentStart + 1));
        }
    }
}
