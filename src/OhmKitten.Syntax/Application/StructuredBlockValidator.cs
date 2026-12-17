using System.Globalization;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class StructuredBlockValidator : IStructuredBlockValidator
{
    private const string StructErrorCode = "OHM-STR-001";
    private const string StructErrorMessage = "Struct error";
    private const string StructShapeCode = "OHM-STR-002";
    private const string LineNestingMessage = "Line IF nesting";
    private const string StackOverflowCode = "OHM-STR-003";
    private const string StackOverflowMessage = "Struct stack overflow!";

    public StructuredValidationResult Validate(
        IReadOnlyList<ExpandedLineNode> lines,
        IStructuredStatementParser parser)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(parser);

        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index] is null)
            {
                throw new ArgumentException("Validation input must not hold null lines.", nameof(lines));
            }
        }

        var runner = new Runner(parser);
        return runner.Run(lines);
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

    private static string HeadToken(string text)
    {
        var length = 0;
        while (length < text.Length && !IsBlank(text[length]))
        {
            length++;
        }

        return text.Substring(0, length);
    }

    private sealed class Frame
    {
        internal Frame(
            StructuredStatementKind opener,
            SourceLocation openLocation,
            LineProvenance openProvenance)
        {
            Opener = opener;
            OpenLocation = openLocation;
            OpenProvenance = openProvenance;
        }

        internal StructuredStatementKind Opener { get; }

        internal bool ElseSeen { get; set; }

        internal SourceLocation OpenLocation { get; }

        internal LineProvenance OpenProvenance { get; }

        internal bool IsIf => Opener == StructuredStatementKind.IfBlock;
    }

    private sealed class Runner
    {
        private readonly IStructuredStatementParser _parser;
        private readonly List<ExpandedLineNode> _output = new();
        private readonly List<StructuredOccurrence> _occurrences = new();
        private readonly List<ProvenanceDiagnostic> _diagnostics = new();
        private readonly List<Frame> _stack = new();

        internal Runner(IStructuredStatementParser parser)
        {
            _parser = parser;
        }

        internal StructuredValidationResult Run(IReadOnlyList<ExpandedLineNode> lines)
        {
            for (var index = 0; index < lines.Count; index++)
            {
                Visit(index, lines[index]);
            }

            DrainUnclosed();
            return StructuredValidationResult.FromParts(_output, _occurrences, _diagnostics);
        }

        private void Visit(int lineIndex, ExpandedLineNode input)
        {
            _output.Add(input);

            var line = input.Line;
            var statementIndex = 0;
            while (statementIndex < line.Statements.Count)
            {
                if (!_parser.TryParse(line, statementIndex, out var parsed) || parsed is null)
                {
                    VisitEmbeddedCloser(lineIndex, input, line, statementIndex, searchStart: 0);
                    statementIndex++;
                    continue;
                }

                WrapParserDiagnostics(parsed, input.Provenance);
                var nextIndex = VisitStructured(lineIndex, input, line, statementIndex, parsed.Node);
                if (parsed.Node.Kind == StructuredStatementKind.OpenBrace)
                {
                    VisitEmbeddedCloser(lineIndex, input, line, statementIndex, searchStart: 1);
                }

                statementIndex = nextIndex;
            }
        }

        private int VisitStructured(
            int lineIndex,
            ExpandedLineNode input,
            LineNode line,
            int statementIndex,
            StructuredStatementNode node)
        {
            var location = HeadLocation(line, statementIndex);
            _occurrences.Add(StructuredOccurrence.FromParts(node, lineIndex, statementIndex));

            switch (node.Kind)
            {
                case StructuredStatementKind.IfBlock:
                    Open(node.Kind, location, input.Provenance);
                    return statementIndex + 1;
                case StructuredStatementKind.IfLine:
                    SkipLineBody(lineIndex, line, input.Provenance, statementIndex);
                    return line.Statements.Count;
                case StructuredStatementKind.ElseIfBlock:
                case StructuredStatementKind.ElseIfLine:
                case StructuredStatementKind.Else:
                case StructuredStatementKind.ElseLine:
                    Alternate(input, lineIndex, line, statementIndex, node.Kind, location);
                    return node.Kind == StructuredStatementKind.ElseIfBlock || node.Kind == StructuredStatementKind.Else
                        ? statementIndex + 1
                        : line.Statements.Count;
                case StructuredStatementKind.EndIf:
                    CloseIf(location, input.Provenance);
                    return statementIndex + 1;
                case StructuredStatementKind.WhileLoop:
                case StructuredStatementKind.UntilLoop:
                case StructuredStatementKind.DoLoop:
                case StructuredStatementKind.OpenBrace:
                    Open(node.Kind, location, input.Provenance);
                    return statementIndex + 1;
                case StructuredStatementKind.CloseBrace:
                    CloseBrace(location, input.Provenance);
                    return statementIndex + 1;
                default:
                    return statementIndex + 1;
            }
        }

        private void Open(StructuredStatementKind opener, SourceLocation location, LineProvenance provenance)
        {
            if (_stack.Count >= StructuredLimits.MaxStructureNesting)
            {
                Fail(
                    StackOverflowCode,
                    string.Concat(
                        StackOverflowMessage,
                        ": structured nesting exceeds ",
                        StructuredLimits.MaxStructureNesting.ToString(CultureInfo.InvariantCulture),
                        " levels."),
                    location,
                    provenance);
            }

            _stack.Add(new Frame(opener, location, provenance));
        }

        private void Alternate(
            ExpandedLineNode input,
            int lineIndex,
            LineNode line,
            int statementIndex,
            StructuredStatementKind kind,
            SourceLocation location)
        {
            if (_stack.Count == 0 || !_stack[_stack.Count - 1].IsIf)
            {
                Fail(
                    StructErrorCode,
                    string.Concat(StructErrorMessage, ": EF has no open IF."),
                    location,
                    input.Provenance);
            }
            else if (_stack[_stack.Count - 1].ElseSeen)
            {
                Fail(
                    StructErrorCode,
                    string.Concat(StructErrorMessage, ": EF appears after a bare EF in one IF block."),
                    location,
                    input.Provenance);
            }
            else if (kind == StructuredStatementKind.Else || kind == StructuredStatementKind.ElseLine)
            {
                _stack[_stack.Count - 1].ElseSeen = true;
            }

            if (kind == StructuredStatementKind.ElseIfLine || kind == StructuredStatementKind.ElseLine)
            {
                SkipLineBody(lineIndex, line, input.Provenance, statementIndex);
            }
        }

        private void CloseIf(SourceLocation location, LineProvenance provenance)
        {
            if (_stack.Count == 0)
            {
                Fail(
                    StructErrorCode,
                    string.Concat(StructErrorMessage, ": FI has no open IF."),
                    location,
                    provenance);
                return;
            }

            var top = _stack[_stack.Count - 1];
            if (!top.IsIf)
            {
                Fail(
                    StructErrorCode,
                    string.Concat(StructErrorMessage, ": FI does not close the open ", FrameName(top.Opener), " block."),
                    location,
                    provenance);
                return;
            }

            _stack.RemoveAt(_stack.Count - 1);
        }

        private void CloseBrace(SourceLocation location, LineProvenance provenance)
        {
            if (_stack.Count == 0)
            {
                Fail(
                    StructErrorCode,
                    string.Concat(StructErrorMessage, ": '}' has no open block."),
                    location,
                    provenance);
                return;
            }

            var top = _stack[_stack.Count - 1];
            if (top.IsIf)
            {
                Fail(
                    StructErrorCode,
                    string.Concat(StructErrorMessage, ": '}' does not close the open IF block."),
                    location,
                    provenance);
                return;
            }

            _stack.RemoveAt(_stack.Count - 1);
        }

        private void SkipLineBody(int lineIndex, LineNode line, LineProvenance provenance, int openerIndex)
        {
            for (var index = openerIndex + 1; index < line.Statements.Count; index++)
            {
                var head = HeadToken(line.Statements[index].Text);
                if (!StructuredMnemonic.TryParseHead(head, out var parsed))
                {
                    continue;
                }

                if (parsed == StructuredHead.Exit)
                {
                    if (_parser.TryParse(line, index, out var exit) && exit is not null)
                    {
                        WrapParserDiagnostics(exit, provenance);
                        _occurrences.Add(StructuredOccurrence.FromParts(exit.Node, lineIndex, index));
                    }

                    continue;
                }

                Fail(
                    StructShapeCode,
                    string.Concat(LineNestingMessage, ": '", head, "' must not appear in a line IF body."),
                    HeadLocation(line, index),
                    provenance);
            }
        }

        private void DrainUnclosed()
        {
            for (var index = _stack.Count - 1; index >= 0; index--)
            {
                var frame = _stack[index];
                Fail(
                    StructErrorCode,
                    frame.IsIf
                        ? string.Concat(StructErrorMessage, ": the IF block has no FI.")
                        : string.Concat(StructErrorMessage, ": the ", FrameName(frame.Opener), " block has no '}'."),
                    frame.OpenLocation,
                    frame.OpenProvenance);
            }

            _stack.Clear();
        }

        private void VisitEmbeddedCloser(
            int lineIndex,
            ExpandedLineNode input,
            LineNode line,
            int statementIndex,
            int searchStart)
        {
            var statement = line.Statements[statementIndex];
            var closerOffset = FindStandaloneCloserOffset(statement.Text, searchStart);
            if (closerOffset < 0)
            {
                return;
            }

            var closerText = statement.Text.Substring(closerOffset);
            var closerColumn = statement.Column + closerOffset;
            var synthetic = LineNode.FromParts(
                null,
                new[] { StatementNode.FromText(closerText, closerColumn) },
                null,
                line.Location,
                closerText);

            if (!_parser.TryParse(synthetic, 0, out var closerParsed) || closerParsed is null)
            {
                return;
            }

            WrapParserDiagnostics(closerParsed, input.Provenance);
            var closerLocation = new SourceLocation(line.Location.SourceName, line.Location.Line, closerColumn);
            _occurrences.Add(StructuredOccurrence.FromParts(closerParsed.Node, lineIndex, statementIndex));
            CloseBrace(closerLocation, input.Provenance);
        }

        private static int FindStandaloneCloserOffset(string text, int searchStart)
        {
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

                if (i >= searchStart && (ch == '}' || ch == ']'))
                {
                    var precededByBlank = i > 0 && IsBlank(text[i - 1]);
                    var followedByBoundary = i + 1 == text.Length || IsBlank(text[i + 1]);
                    if (precededByBlank && followedByBoundary)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private void WrapParserDiagnostics(StructuredStatementParseResult parsed, LineProvenance provenance)
        {
            for (var index = 0; index < parsed.Diagnostics.Count; index++)
            {
                _diagnostics.Add(ProvenanceDiagnostic.FromParts(parsed.Diagnostics[index], provenance));
            }
        }

        private void Fail(string code, string message, SourceLocation location, LineProvenance provenance) =>
            _diagnostics.Add(ProvenanceDiagnostic.FromParts(new Diagnostic(Code(code), location, message), provenance));

        private static SourceLocation HeadLocation(LineNode line, int statementIndex) =>
            new(line.Location.SourceName, line.Location.Line, line.Statements[statementIndex].Column);

        private static string FrameName(StructuredStatementKind opener) => opener switch
        {
            StructuredStatementKind.IfBlock => "IF",
            StructuredStatementKind.WhileLoop => "WHILE",
            StructuredStatementKind.UntilLoop => "UNTIL",
            StructuredStatementKind.DoLoop => "DO",
            _ => "'{'"
        };
    }
}
