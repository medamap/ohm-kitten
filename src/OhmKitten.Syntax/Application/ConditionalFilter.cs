using System.Globalization;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class ConditionalFilter : IConditionalFilter
{
    private const string MissingIfCode = "OHM-CND-001";
    private const string MissingIfMessage = "Missing $IF";
    private const string MissingEndifMessage = "Missing $ENDIF";
    private const string NestingOverflowMessage = "$IF nesting overflow!";
    private const string IllegalExpressionCode = "OHM-SYN-004";
    private const string IllegalExpressionMessage = "Illegal expression";
    private const string IllegalStringCode = "OHM-SYN-003";
    private const string IllegalStringMessage = "Illegal string";
    private const string MultiStatementCode = "OHM-SYN-007";
    private const string MultiStatementMessage = "Multi S. error";

    public ConditionalFilterResult Filter(
        IReadOnlyList<ExpandedLineNode> lines,
        IExpressionEvaluator evaluator,
        ConditionalFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(evaluator);

        if (!context.IsValid)
        {
            throw new ArgumentException("A conditional-filter context with a pass and a symbol resolver is required.", nameof(context));
        }

        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index] is null)
            {
                throw new ArgumentException("Filter input must not hold null lines.", nameof(lines));
            }
        }

        var runner = new Runner(evaluator, context);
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

    private static bool IsConditionalKind(DollarCommandKind kind) =>
        kind == DollarCommandKind.If
        || kind == DollarCommandKind.If1
        || kind == DollarCommandKind.If2
        || kind == DollarCommandKind.Else
        || kind == DollarCommandKind.Endif;

    private sealed class Frame
    {
        internal Frame(
            DollarCommandKind opener,
            bool parentActive,
            bool taken,
            bool broken,
            SourceLocation openLocation,
            LineProvenance openProvenance)
        {
            Opener = opener;
            ParentActive = parentActive;
            Taken = taken;
            Broken = broken;
            OpenLocation = openLocation;
            OpenProvenance = openProvenance;
        }

        internal DollarCommandKind Opener { get; }

        internal bool ParentActive { get; }

        internal bool Taken { get; }

        internal bool Broken { get; }

        internal bool ElseSeen { get; set; }

        internal SourceLocation OpenLocation { get; }

        internal LineProvenance OpenProvenance { get; }

        internal bool BranchActive =>
            ParentActive && !Broken && (ElseSeen ? !Taken : Taken);
    }

    private sealed class Runner
    {
        private readonly IExpressionEvaluator _evaluator;
        private readonly ConditionalFilterContext _context;
        private readonly List<ExpandedLineNode> _output = new();
        private readonly List<ProvenanceDiagnostic> _diagnostics = new();
        private readonly List<Frame> _stack = new();

        internal Runner(IExpressionEvaluator evaluator, ConditionalFilterContext context)
        {
            _evaluator = evaluator;
            _context = context;
        }

        internal ConditionalFilterResult Run(IReadOnlyList<ExpandedLineNode> lines)
        {
            for (var index = 0; index < lines.Count; index++)
            {
                Visit(lines[index]);
            }

            DrainUnclosed();
            return ConditionalFilterResult.FromLines(_output, _diagnostics);
        }

        private bool Active => _stack.Count == 0 || _stack[_stack.Count - 1].BranchActive;

        private void Visit(ExpandedLineNode input)
        {
            var line = input.Line;
            if (line.Statements.Count == 1
                && DollarCommandMnemonic.TryParseHead(HeadToken(line.Statements[0].Text), out var kind)
                && IsConditionalKind(kind))
            {
                VisitDirective(input, kind);
                return;
            }

            if (!Active)
            {
                return;
            }

            ReportSharedLineDirective(line, input.Provenance);
            _output.Add(input);
        }

        private void ReportSharedLineDirective(LineNode line, LineProvenance provenance)
        {
            for (var index = 0; index < line.Statements.Count; index++)
            {
                var statement = line.Statements[index];
                if (DollarCommandMnemonic.TryParseHead(HeadToken(statement.Text), out var kind)
                    && IsConditionalKind(kind))
                {
                    Fail(
                        MultiStatementCode,
                        string.Concat(MultiStatementMessage, ": '", HeadToken(statement.Text), "' must stand alone on its line."),
                        DirectiveLocation(line, statement),
                        provenance);
                    return;
                }
            }
        }

        private void VisitDirective(ExpandedLineNode input, DollarCommandKind kind)
        {
            var line = input.Line;
            var statement = line.Statements[0];
            var location = DirectiveLocation(line, statement);
            var active = Active;

            switch (kind)
            {
                case DollarCommandKind.If:
                case DollarCommandKind.If1:
                case DollarCommandKind.If2:
                    Open(input, kind, location, active);
                    break;
                case DollarCommandKind.Else:
                    Alternate(input, location);
                    break;
                default:
                    Close(input, location);
                    break;
            }

            PreserveDirectiveSymbol(input, active);
        }

        private void Open(ExpandedLineNode input, DollarCommandKind kind, SourceLocation location, bool active)
        {
            if (_stack.Count >= ConditionalLimits.MaxIfNesting)
            {
                Fail(
                    MissingIfCode,
                    string.Concat(
                        NestingOverflowMessage,
                        ": $IF nesting exceeds ",
                        ConditionalLimits.MaxIfNesting.ToString(CultureInfo.InvariantCulture),
                        " levels."),
                    location,
                    input.Provenance);
                _stack.Add(new Frame(kind, active, taken: false, broken: true, location, input.Provenance));
                return;
            }

            var taken = active && Decide(kind, OperandRegion(input.Line.Statements[0].Text), location, input.Provenance);
            _stack.Add(new Frame(kind, active, taken, broken: false, location, input.Provenance));
        }

        private void Alternate(ExpandedLineNode input, SourceLocation location)
        {
            if (_stack.Count == 0)
            {
                Fail(
                    MissingIfCode,
                    string.Concat(MissingIfMessage, ": $ELSE has no open $IF."),
                    location,
                    input.Provenance);
                return;
            }

            var top = _stack[_stack.Count - 1];
            if (top.ElseSeen)
            {
                Fail(
                    MissingIfCode,
                    string.Concat(MissingIfMessage, ": $ELSE appears twice in one $IF block."),
                    location,
                    input.Provenance);
                return;
            }

            top.ElseSeen = true;
        }

        private void Close(ExpandedLineNode input, SourceLocation location)
        {
            if (_stack.Count == 0)
            {
                Fail(
                    MissingIfCode,
                    string.Concat(MissingIfMessage, ": $ENDIF has no open $IF."),
                    location,
                    input.Provenance);
                return;
            }

            _stack.RemoveAt(_stack.Count - 1);
        }

        private bool Decide(DollarCommandKind kind, string operandText, SourceLocation location, LineProvenance provenance)
        {
            if (kind == DollarCommandKind.If1)
            {
                return _context.Pass == 1;
            }

            if (kind == DollarCommandKind.If2)
            {
                return _context.Pass == 2;
            }

            if (!ConditionalConditionSyntax.TryParseCondition(operandText, out var condition, out var error, out var detail))
            {
                Fail(
                    error == ConditionalConditionError.UnterminatedString ? IllegalStringCode : IllegalExpressionCode,
                    string.Concat(
                        error == ConditionalConditionError.UnterminatedString ? IllegalStringMessage : IllegalExpressionMessage,
                        ": ",
                        detail),
                    location,
                    provenance);
                return false;
            }

            if (condition!.Kind == ConditionalConditionKind.StringComparison)
            {
                var equal = string.Equals(condition.LeftText, condition.RightText, StringComparison.Ordinal);
                return condition.OperatorToken == "=" ? equal : !equal;
            }

            var value = _evaluator.Evaluate(
                condition.NumericExpression!,
                new ExpressionEvaluationContext(_context.LocationCounter, _context.SymbolResolver, (uint)location.Line));
            if (value.IsResolved)
            {
                return value.Value != 0;
            }

            if (value.IsError)
            {
                var code = IllegalExpressionCode;
                if (DiagnosticCode.TryCreate(value.Error.Code, out _))
                {
                    code = value.Error.Code;
                }

                Fail(code, value.Error.Message, location, provenance);
            }

            return false;
        }

        private void DrainUnclosed()
        {
            for (var index = _stack.Count - 1; index >= 0; index--)
            {
                var frame = _stack[index];
                Fail(
                    MissingIfCode,
                    string.Concat(
                        MissingEndifMessage,
                        ": the ",
                        DollarCommandMnemonic.CanonicalName(frame.Opener),
                        " block has no $ENDIF."),
                    frame.OpenLocation,
                    frame.OpenProvenance);
            }

            _stack.Clear();
        }

        private void PreserveDirectiveSymbol(ExpandedLineNode input, bool active)
        {
            if (!active || input.Line.Symbol is null)
            {
                return;
            }

            var preserved = LineNode.FromParts(
                input.Line.Symbol,
                Array.Empty<StatementNode>(),
                input.Line.Comment,
                input.Line.Location,
                string.Empty);
            _output.Add(ExpandedLineNode.FromParts(preserved, input.Provenance));
        }

        private void Fail(string code, string message, SourceLocation location, LineProvenance provenance) =>
            _diagnostics.Add(ProvenanceDiagnostic.FromParts(new Diagnostic(Code(code), location, message), provenance));

        private static SourceLocation DirectiveLocation(LineNode line, StatementNode statement) =>
            new(line.Location.SourceName, line.Location.Line, statement.Column);
    }
}
