using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class PseudoInstructionParser : IPseudoInstructionParser
{
    private const string SyntaxErrorCode = "OHM-SYN-001";
    private const string SyntaxErrorMessage = "Syntax error";
    private const string IllegalStringCode = "OHM-SYN-003";
    private const string IllegalStringMessage = "Illegal string";

    public bool TryParse(
        StatementNode statement,
        string sourceName,
        int lineNumber,
        PseudoInstructionParserOptions options,
        out PseudoInstructionParseResult? result)
    {
        ArgumentNullException.ThrowIfNull(statement);

        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("A source name must not be empty.", nameof(sourceName));
        }

        if (lineNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lineNumber), "Source lines are one-based.");
        }

        if (!options.IsValid)
        {
            throw new ArgumentException("Parser options with a string-literal code page are required.", nameof(options));
        }

        result = null;

        var text = statement.Text;
        var headEnd = HeadTokenEnd(text);
        var head = text.Substring(0, headEnd);
        if (!PseudoInstructionMnemonic.TryParseName(head, out var kind))
        {
            return false;
        }

        var regionStart = headEnd;
        while (regionStart < text.Length && IsTrivia(text[regionStart]))
        {
            regionStart++;
        }

        var diagnostics = new List<Diagnostic>();
        var operands = new List<PseudoInstructionOperand>();
        if (regionStart < text.Length)
        {
            var scanner = new Scanner(text, regionStart, statement.Column, kind, options, sourceName, lineNumber);
            scanner.ReadOperands(operands, diagnostics);
        }

        result = PseudoInstructionParseResult.FromNode(
            PseudoInstructionNode.FromParts(kind, head, operands),
            diagnostics);
        return true;
    }

    private static int HeadTokenEnd(string text)
    {
        var position = 0;
        while (position < text.Length && !IsTrivia(text[position]))
        {
            position++;
        }

        return position;
    }

    private static bool IsTrivia(char value) => value == ' ' || value == '\t' || value == '\r' || value == '\n';

    private static bool AcceptsColonSeparator(PseudoInstructionKind kind, PseudoInstructionParserOptions options) =>
        options.ColonAsDataSeparator
        && (kind == PseudoInstructionKind.Db || kind == PseudoInstructionKind.Dm || kind == PseudoInstructionKind.Dw);

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }

    private sealed class Scanner
    {
        private readonly string _text;
        private readonly int _statementColumn;
        private readonly PseudoInstructionKind _kind;
        private readonly PseudoInstructionParserOptions _options;
        private readonly string _sourceName;
        private readonly int _lineNumber;

        internal Scanner(
            string text,
            int regionStart,
            int statementColumn,
            PseudoInstructionKind kind,
            PseudoInstructionParserOptions options,
            string sourceName,
            int lineNumber)
        {
            _text = text;
            Position = regionStart;
            _statementColumn = statementColumn;
            _kind = kind;
            _options = options;
            _sourceName = sourceName;
            _lineNumber = lineNumber;
        }

        private int Position { get; set; }

        internal void ReadOperands(List<PseudoInstructionOperand> operands, List<Diagnostic> diagnostics)
        {
            var itemStart = Position;
            var position = Position;
            while (position < _text.Length)
            {
                var current = _text[position];
                if (OperandLiteralSyntax.IsQuote(current))
                {
                    if (OperandLiteralSyntax.TryRead(_text, position, out var endExclusive, out _))
                    {
                        position = endExclusive;
                        continue;
                    }

                    // Provisional: an unterminated quote runs to the region end,
                    // and the item reader reports OHM-SYN-003 there.
                    position = _text.Length;
                    continue;
                }

                if (current == ',')
                {
                    AddItem(operands, diagnostics, itemStart, position, position);
                    position++;
                    itemStart = position;
                    continue;
                }

                if (current == ':' && AcceptsColonSeparator(_kind, _options))
                {
                    if (ColonRunLength(position) == 1)
                    {
                        AddItem(operands, diagnostics, itemStart, position, position);
                        position++;
                        itemStart = position;
                    }
                    else
                    {
                        position += ColonRunLength(position);
                    }

                    continue;
                }

                position++;
            }

            AddItem(operands, diagnostics, itemStart, position, position);
        }

        private int ColonRunLength(int position)
        {
            var length = 0;
            while (position + length < _text.Length && _text[position + length] == ':')
            {
                length++;
            }

            return length;
        }

        private void AddItem(
            List<PseudoInstructionOperand> operands,
            List<Diagnostic> diagnostics,
            int start,
            int end,
            int separatorPosition)
        {
            var contentStart = start;
            while (contentStart < end && IsTrivia(_text[contentStart]))
            {
                contentStart++;
            }

            var contentEnd = end;
            while (contentEnd > contentStart && IsTrivia(_text[contentEnd - 1]))
            {
                contentEnd--;
            }

            if (contentEnd == contentStart)
            {
                diagnostics.Add(new Diagnostic(
                    Code(SyntaxErrorCode),
                    new SourceLocation(_sourceName, _lineNumber, ColumnAt(separatorPosition)),
                    string.Concat(
                        SyntaxErrorMessage,
                        ": an empty operand item carries no value or string.")));
                return;
            }

            var itemText = _text.Substring(contentStart, contentEnd - contentStart);
            var column = ColumnAt(contentStart);
            if (OperandLiteralSyntax.IsQuote(itemText[0]))
            {
                // A well-formed leading string followed by more text means the
                // separator between two items is missing, not that the string
                // itself is broken; only a truly unterminated quote is OHM-SYN-003.
                if (!OperandLiteralSyntax.TryRead(itemText, 0, out var literalEnd, out var value))
                {
                    diagnostics.Add(new Diagnostic(
                        Code(IllegalStringCode),
                        new SourceLocation(_sourceName, _lineNumber, column),
                        string.Concat(IllegalStringMessage, ": the string literal is unterminated.")));
                }
                else if (literalEnd != itemText.Length)
                {
                    diagnostics.Add(new Diagnostic(
                        Code(SyntaxErrorCode),
                        new SourceLocation(_sourceName, _lineNumber, ColumnAt(contentStart + literalEnd)),
                        string.Concat(
                            SyntaxErrorMessage,
                            ": a separator is missing between operand items.")));
                }
                else
                {
                    operands.Add(PseudoInstructionOperand.FromStringLiteral(itemText, value));
                }

                return;
            }

            operands.Add(PseudoInstructionOperand.FromExpressionText(itemText));
        }

        private int ColumnAt(int position) =>
            _statementColumn + position;
    }
}
