using System.Globalization;
using System.Text;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class MacroExpander : IMacroExpander
{
    private const string SyntaxErrorCode = "OHM-SYN-001";
    private const string SyntaxErrorMessage = "Syntax error";
    private const string IllegalExpressionCode = "OHM-SYN-004";
    private const string IllegalExpressionMessage = "Illegal expression";
    private const string MultiStatementCode = "OHM-SYN-007";
    private const string MultiStatementMessage = "Multi S. error";
    private const string MissingEndmCode = "OHM-MAC-001";
    private const string MissingEndmMessage = "Missing ENDM";
    private const string MacroWorkOverflowCode = "OHM-MAC-002";
    private const string MacroWorkOverflowMessage = "ﾏｸﾛﾜｰｸ overflow!";
    private const string MacroCycleCode = "OHM-MAC-003";
    private const string MacroCycleMessage = "Macro cycle detected";

    public MacroExpansionResult Expand(IReadOnlyList<ExpandedLineNode> lines, IMacroLocalNamer namer)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(namer);

        var flat = new List<LineNode>(lines.Count);
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index] is null)
            {
                throw new ArgumentException("Expansion input must not hold null lines.", nameof(lines));
            }

            flat.Add(lines[index].Line);
        }

        var runner = new Runner(namer);
        return runner.Run(flat, lines);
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

        return text.Substring(position);
    }

    private sealed class Runner
    {
        private readonly IMacroLocalNamer _namer;
        private readonly MacroTable _table = new();
        private readonly List<ExpandedLineNode> _output = new();
        private readonly List<ProvenanceDiagnostic> _diagnostics = new();
        private readonly List<StackEntry> _macroStack = new();
        private int _nextExpansionId = 1;
        private int _generatedLines;
        private bool _aborted;

        internal Runner(IMacroLocalNamer namer)
        {
            _namer = namer;
        }

        internal MacroExpansionResult Run(List<LineNode> flat, IReadOnlyList<ExpandedLineNode> lines)
        {
            Collect(flat, lines);
            ExpandTopLevel(flat, lines);
            return MacroExpansionResult.FromLines(_output, _diagnostics);
        }

        private void Collect(List<LineNode> flat, IReadOnlyList<ExpandedLineNode> lines)
        {
            var index = 0;
            while (index < flat.Count)
            {
                if (TryClassifySingle(flat[index], out var kind) && kind == MacroDirectiveKind.Macro)
                {
                    index = CollectOne(flat, lines, index);
                    continue;
                }

                if (TryClassifySingle(flat[index], out kind) && kind == MacroDirectiveKind.Rept)
                {
                    index = SkipRegion(flat, index);
                    continue;
                }

                index++;
            }
        }

        private int CollectOne(List<LineNode> flat, IReadOnlyList<ExpandedLineNode> lines, int headerIndex)
        {
            var header = flat[headerIndex];
            var headerProvenance = lines[headerIndex].Provenance;
            var scan = ScanBlock(flat, headerIndex + 1, scanIndex => lines[scanIndex].Provenance, emitDiagnostics: true);
            if (!scan.Closed)
            {
                Fail(
                    MissingEndmCode,
                    string.Concat(MissingEndmMessage, ": the MACRO header has no ENDM."),
                    header.Location,
                    headerProvenance);
                return flat.Count;
            }

            if (header.Symbol is null)
            {
                Fail(
                    "OHM-SYN-002",
                    "Illegal symbol: a MACRO header requires a line-head symbol.",
                    header.Location,
                    headerProvenance);
                return scan.EndExclusive;
            }

            if (OperandRegion(header.Statements[0].Text).Length != 0)
            {
                Fail(
                    SyntaxErrorCode,
                    string.Concat(SyntaxErrorMessage, ": MACRO takes no operands; the line-head symbol names the macro."),
                    header.Location,
                    headerProvenance);
                return scan.EndExclusive;
            }

            var body = new List<LineNode>(scan.KeptIndexes.Count);
            for (var kept = 0; kept < scan.KeptIndexes.Count; kept++)
            {
                body.Add(flat[scan.KeptIndexes[kept]]);
            }

            var tableDiagnostics = _table.Define(header.Symbol, body, header.Location);
            for (var index = 0; index < tableDiagnostics.Count; index++)
            {
                _diagnostics.Add(ProvenanceDiagnostic.FromParts(tableDiagnostics[index], headerProvenance));
            }

            return scan.EndExclusive;
        }

        private void ExpandTopLevel(List<LineNode> flat, IReadOnlyList<ExpandedLineNode> lines)
        {
            var index = 0;
            while (index < flat.Count && !_aborted)
            {
                var line = flat[index];
                var provenance = lines[index].Provenance;
                if (line.Statements.Count == 0)
                {
                    _output.Add(lines[index]);
                    index++;
                    continue;
                }

                var head = HeadToken(line.Statements[0].Text);
                if (MacroMnemonic.TryParseDirective(head, out var kind))
                {
                    if (line.Statements.Count != 1)
                    {
                        FailMulti(provenance, line, "a macro directive must stand alone on its line.");
                        _output.Add(lines[index]);
                        index++;
                        continue;
                    }

                    if (kind == MacroDirectiveKind.Macro)
                    {
                        EmitHeaderComment(line, provenance);
                        index = SkipRegion(flat, index);
                        continue;
                    }

                    if (kind == MacroDirectiveKind.Rept)
                    {
                        index = ExpandTopRepeat(flat, lines, index);
                        continue;
                    }

                    FailStrayEnd(provenance, line, kind);
                    index++;
                    continue;
                }

                if (_table.TryGet(head, out var definition) && definition is not null)
                {
                    if (line.Statements.Count != 1)
                    {
                        FailMulti(provenance, line, "a macro call must stand alone on its line.");
                        _output.Add(lines[index]);
                        index++;
                        continue;
                    }

                    ExpandCall(definition, line, provenance, depth: 0);
                    index++;
                    continue;
                }

                _output.Add(lines[index]);
                index++;
            }
        }

        private int ExpandTopRepeat(List<LineNode> flat, IReadOnlyList<ExpandedLineNode> lines, int repeatIndex)
        {
            var repeat = flat[repeatIndex];
            var provenance = lines[repeatIndex].Provenance;
            var operand = MacroSubstitutionSyntax.SubstituteParameters(
                OperandRegion(repeat.Statements[0].Text),
                Array.Empty<string>());
            var scan = ScanBlock(flat, repeatIndex + 1, scanIndex => lines[scanIndex].Provenance, emitDiagnostics: true);
            if (!scan.Closed)
            {
                Fail(
                    MissingEndmCode,
                    string.Concat(MissingEndmMessage, ": the REPT block has no ENDM."),
                    repeat.Location,
                    provenance);
                return flat.Count;
            }

            if (!TryRepeatCount(operand, repeat.Location, provenance, out var count))
            {
                return scan.EndExclusive;
            }

            var silentBefore = _output.Count;
            if (count == 0)
            {
                FinishAttachment(repeat.Symbol, repeat.Comment, provenance, repeat.Location, silentBefore);
                return scan.EndExclusive;
            }

            var block = new List<LineNode>(scan.KeptIndexes.Count);
            for (var kept = 0; kept < scan.KeptIndexes.Count; kept++)
            {
                block.Add(flat[scan.KeptIndexes[kept]]);
            }

            var substituted = SubstituteScopeLines(block, Array.Empty<string>());
            IterateRepeat(substituted, repeat, provenance, parentDepth: 0, count);
            return scan.EndExclusive;
        }

        private void IterateRepeat(
            List<LineNode> substituted,
            LineNode repeatLine,
            LineProvenance repeatProvenance,
            int parentDepth,
            int count)
        {
            if (parentDepth + 1 > MacroLimits.MaxExpansionNesting)
            {
                FailWorkOverflow(
                    string.Concat(
                        "macro expansion exceeds ",
                        MacroLimits.MaxExpansionNesting.ToString(CultureInfo.InvariantCulture),
                        " nesting levels."),
                    repeatLine.Location,
                    repeatProvenance);
                return;
            }

            var definitionId = _table.ReserveDefinitionId();
            var before = _output.Count;
            for (var iteration = 0; iteration < count; iteration++)
            {
                if (_aborted)
                {
                    break;
                }

                var scope = new Scope(
                    ExpansionKind.Repeat,
                    definitionId,
                    NextExpansionId(),
                    string.Empty,
                    repeatLine.Location,
                    parentDepth + 1,
                    repeatProvenance);
                if (ProcessScopeLines(substituted, scope))
                {
                    break;
                }
            }

            FinishAttachment(repeatLine.Symbol, repeatLine.Comment, repeatProvenance, repeatLine.Location, before);
        }

        private void ExpandCall(MacroDefinition definition, LineNode callLine, LineProvenance callProvenance, int depth)
        {
            var actuals = MacroSubstitutionSyntax.SplitActuals(OperandRegion(callLine.Statements[0].Text));
            if (IsCycle(definition.Id, actuals))
            {
                FailCycle(definition, callLine.Location, callProvenance);
                return;
            }

            if (depth + 1 > MacroLimits.MaxExpansionNesting)
            {
                FailWorkOverflow(
                    string.Concat(
                        "macro expansion exceeds ",
                        MacroLimits.MaxExpansionNesting.ToString(CultureInfo.InvariantCulture),
                        " nesting levels."),
                    callLine.Location,
                    callProvenance);
                return;
            }

            var scope = new Scope(
                ExpansionKind.Macro,
                definition.Id,
                NextExpansionId(),
                definition.Name,
                callLine.Location,
                depth + 1,
                callProvenance);
            var substituted = SubstituteScopeLines(definition.BodyLines, actuals);
            var before = _output.Count;
            _macroStack.Add(new StackEntry(definition.Id, definition.Name, actuals, callLine.Location));
            try
            {
                ProcessScopeLines(substituted, scope);
            }
            finally
            {
                _macroStack.RemoveAt(_macroStack.Count - 1);
            }

            FinishAttachment(callLine.Symbol, callLine.Comment, provenance: callProvenance, site: callLine.Location, before);
        }

        private bool IsCycle(MacroDefinitionId definitionId, IReadOnlyList<string> actuals)
        {
            for (var index = 0; index < _macroStack.Count; index++)
            {
                if (_macroStack[index].DefinitionId == definitionId && ActualsEqual(_macroStack[index].Actuals, actuals))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ActualsEqual(IReadOnlyList<string> left, IReadOnlyList<string> right)
        {
            if (left.Count != right.Count)
            {
                return false;
            }

            for (var index = 0; index < left.Count; index++)
            {
                if (!string.Equals(left[index], right[index], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private bool ProcessScopeLines(List<LineNode> body, Scope scope)
        {
            var index = 0;
            while (index < body.Count && !_aborted)
            {
                var line = body[index];
                var lineProvenance = ScopeLineProvenance(scope, line.Location);
                if (line.Statements.Count == 0)
                {
                    EmitScopeLine(line, lineProvenance, scope);
                    index++;
                    continue;
                }

                var head = HeadToken(line.Statements[0].Text);
                if (MacroMnemonic.TryParseDirective(head, out var kind))
                {
                    if (line.Statements.Count != 1)
                    {
                        FailMulti(lineProvenance, line, "a macro directive must stand alone on its line.");
                        EmitScopeLine(line, lineProvenance, scope);
                        index++;
                        continue;
                    }

                    if (kind == MacroDirectiveKind.Macro)
                    {
                        Fail(
                            SyntaxErrorCode,
                            string.Concat(SyntaxErrorMessage, ": nested MACRO definitions are not supported."),
                            line.Location,
                            lineProvenance);
                        index++;
                        continue;
                    }

                    if (kind == MacroDirectiveKind.Endm)
                    {
                        Fail(
                            SyntaxErrorCode,
                            string.Concat(SyntaxErrorMessage, ": ENDM has no open MACRO or REPT."),
                            line.Location,
                            lineProvenance);
                        EmitStraySymbol(line, lineProvenance);
                        index++;
                        continue;
                    }

                    if (kind == MacroDirectiveKind.Exitm)
                    {
                        EmitStraySymbol(line, lineProvenance);
                        return true;
                    }

                    index = ExpandNestedRepeat(body, scope, index);
                    continue;
                }

                if (_table.TryGet(head, out var definition) && definition is not null)
                {
                    if (line.Statements.Count != 1)
                    {
                        FailMulti(lineProvenance, line, "a macro call must stand alone on its line.");
                        EmitScopeLine(line, lineProvenance, scope);
                        index++;
                        continue;
                    }

                    ExpandCall(definition, line, lineProvenance, scope.Depth);
                    index++;
                    continue;
                }

                EmitScopeLine(line, lineProvenance, scope);
                index++;
            }

            return false;
        }

        private int ExpandNestedRepeat(List<LineNode> body, Scope scope, int repeatIndex)
        {
            var repeat = body[repeatIndex];
            var repeatProvenance = ScopeLineProvenance(scope, repeat.Location);
            var operand = OperandRegion(repeat.Statements[0].Text);
            var scan = ScanNested(body, repeatIndex + 1, scope, emitDiagnostics: true);
            if (!scan.Closed)
            {
                Fail(
                    MissingEndmCode,
                    string.Concat(MissingEndmMessage, ": the REPT block has no ENDM."),
                    repeat.Location,
                    repeatProvenance);
                return body.Count;
            }

            if (!TryRepeatCount(operand, repeat.Location, repeatProvenance, out var count))
            {
                return scan.EndExclusive;
            }

            if (count == 0)
            {
                var silentBefore = _output.Count;
                FinishAttachment(repeat.Symbol, repeat.Comment, provenance: repeatProvenance, site: repeat.Location, silentBefore);
                return scan.EndExclusive;
            }

            var block = new List<LineNode>(scan.KeptIndexes.Count);
            for (var kept = 0; kept < scan.KeptIndexes.Count; kept++)
            {
                block.Add(body[scan.KeptIndexes[kept]]);
            }

            IterateRepeat(block, repeat, repeatProvenance, scope.Depth, count);
            return scan.EndExclusive;
        }

        private ScanResult ScanNested(List<LineNode> body, int start, Scope scope, bool emitDiagnostics) =>
            ScanBlock(body, start, scanIndex => ScopeLineProvenance(scope, body[scanIndex].Location), emitDiagnostics);

        private ScanResult ScanBlock(
            IReadOnlyList<LineNode> lines,
            int start,
            Func<int, LineProvenance> provenanceFor,
            bool emitDiagnostics)
        {
            var kept = new List<int>();
            var depth = 0;
            var index = start;
            while (index < lines.Count)
            {
                if (TryClassifySingle(lines[index], out var kind))
                {
                    if (kind == MacroDirectiveKind.Rept)
                    {
                        kept.Add(index);
                        depth++;
                        index++;
                        continue;
                    }

                    if (kind == MacroDirectiveKind.Endm)
                    {
                        if (depth == 0)
                        {
                            return new ScanResult(closed: true, endExclusive: index + 1, kept);
                        }

                        kept.Add(index);
                        depth--;
                        index++;
                        continue;
                    }

                    if (kind == MacroDirectiveKind.Macro)
                    {
                        if (emitDiagnostics)
                        {
                            Fail(
                                SyntaxErrorCode,
                                string.Concat(SyntaxErrorMessage, ": nested MACRO definitions are not supported."),
                                lines[index].Location,
                                provenanceFor(index));
                        }

                        index = SkipRegion(lines, index);
                        continue;
                    }

                    kept.Add(index);
                    index++;
                    continue;
                }

                kept.Add(index);
                index++;
            }

            return new ScanResult(closed: false, endExclusive: lines.Count, kept);
        }

        private static int SkipRegion(IReadOnlyList<LineNode> lines, int openerIndex)
        {
            var depth = 1;
            var index = openerIndex + 1;
            while (index < lines.Count && depth > 0)
            {
                if (TryClassifySingle(lines[index], out var kind))
                {
                    if (kind == MacroDirectiveKind.Macro || kind == MacroDirectiveKind.Rept)
                    {
                        depth++;
                    }
                    else if (kind == MacroDirectiveKind.Endm)
                    {
                        depth--;
                    }
                }

                index++;
            }

            return index;
        }

        private static bool TryClassifySingle(LineNode line, out MacroDirectiveKind kind)
        {
            kind = default;
            if (line.Statements.Count != 1)
            {
                return false;
            }

            return MacroMnemonic.TryParseDirective(HeadToken(line.Statements[0].Text), out kind);
        }

        private static List<LineNode> SubstituteScopeLines(IReadOnlyList<LineNode> raw, IReadOnlyList<string> actuals)
        {
            var substituted = new List<LineNode>(raw.Count);
            for (var index = 0; index < raw.Count; index++)
            {
                var line = raw[index];
                string? symbol = null;
                if (line.Symbol is not null)
                {
                    var rewritten = MacroSubstitutionSyntax.SubstituteParameters(line.Symbol, actuals).Trim(' ', '\t');
                    if (rewritten.Length != 0)
                    {
                        symbol = rewritten;
                    }
                }

                var statements = new List<StatementNode>();
                for (var statement = 0; statement < line.Statements.Count; statement++)
                {
                    var text = MacroSubstitutionSyntax.SubstituteParameters(
                        line.Statements[statement].Text,
                        actuals).Trim(' ', '\t');
                    if (text.Length != 0)
                    {
                        statements.Add(StatementNode.FromText(text, line.Statements[statement].Column));
                    }
                }

                substituted.Add(LineNode.FromParts(symbol, statements, line.Comment, line.Location, line.OriginalText));
            }

            return substituted;
        }

        private bool TryRepeatCount(string operand, SourceLocation location, LineProvenance provenance, out int count)
        {
            count = 0;
            if (!TryParseCount(operand, out var parsed))
            {
                Fail(
                    IllegalExpressionCode,
                    string.Concat(IllegalExpressionMessage, ": '", operand, "' is not a repeat count."),
                    location,
                    provenance);
                return false;
            }

            if (parsed > MacroLimits.MaxReptIterations)
            {
                FailWorkOverflow(
                    string.Concat(
                        "the REPT count exceeds ",
                        MacroLimits.MaxReptIterations.ToString(CultureInfo.InvariantCulture),
                        "."),
                    location,
                    provenance);
                return false;
            }

            count = parsed;
            return true;
        }

        private static bool TryParseCount(string operand, out int count)
        {
            count = 0;
            if (operand.Length == 0)
            {
                return false;
            }

            var value = 0;
            for (var index = 0; index < operand.Length; index++)
            {
                var digit = operand[index];
                if (digit < '0' || digit > '9')
                {
                    return false;
                }

                value = value * 10 + (digit - '0');
                if (value > MacroLimits.MaxReptIterations)
                {
                    count = value;
                    return true;
                }
            }

            count = value;
            return true;
        }

        private void EmitScopeLine(LineNode line, LineProvenance lineProvenance, Scope scope)
        {
            string? symbol = null;
            if (line.Symbol is not null)
            {
                symbol = RewriteLocal(line.Symbol, scope);
                if (symbol.Length == 0)
                {
                    throw new InvalidOperationException("The macro-local port must not rewrite a symbol to blank text.");
                }
            }

            var statements = new List<StatementNode>(line.Statements.Count);
            for (var index = 0; index < line.Statements.Count; index++)
            {
                var rewritten = RewriteLocal(line.Statements[index].Text, scope);
                if (rewritten.Length == 0)
                {
                    throw new InvalidOperationException("The macro-local port must not rewrite a statement to blank text.");
                }

                statements.Add(StatementNode.FromText(rewritten, line.Statements[index].Column));
            }

            var emitted = LineNode.FromParts(symbol, statements, line.Comment, line.Location, line.OriginalText);
            TryEmitGenerated(ExpandedLineNode.FromParts(emitted, lineProvenance));
        }

        private string RewriteLocal(string text, Scope scope) =>
            MacroSubstitutionSyntax.SubstituteLocals(
                text,
                token => _namer.RewriteLocal(scope.DefinitionId, scope.ExpansionId, token));

        private void EmitStraySymbol(LineNode line, LineProvenance provenance)
        {
            if (line.Symbol is null && line.Comment is null)
            {
                return;
            }

            TryEmitGenerated(ExpandedLineNode.FromParts(
                LineNode.FromParts(line.Symbol, Array.Empty<StatementNode>(), line.Comment, line.Location, string.Empty),
                provenance));
        }

        private void EmitHeaderComment(LineNode header, LineProvenance provenance)
        {
            if (header.Comment is null)
            {
                return;
            }

            TryEmitGenerated(ExpandedLineNode.FromParts(
                LineNode.FromParts(null, Array.Empty<StatementNode>(), header.Comment, header.Location, string.Empty),
                provenance));
        }

        private void FinishAttachment(
            string? symbol,
            string? comment,
            LineProvenance provenance,
            SourceLocation site,
            int before)
        {
            if (_output.Count == before)
            {
                EmitStraySymbol(LineNode.FromParts(symbol, Array.Empty<StatementNode>(), comment, site, string.Empty), provenance);
                return;
            }

            if (symbol is null && comment is null)
            {
                return;
            }

            var first = _output[before];
            if (symbol is not null && first.Line.Symbol is not null)
            {
                var label = ExpandedLineNode.FromParts(
                    LineNode.FromParts(symbol, Array.Empty<StatementNode>(), comment, site, string.Empty),
                    provenance);
                if (_generatedLines >= MacroLimits.MaxExpandedLines)
                {
                    FailWorkOverflow(
                        string.Concat(
                            "expansion exceeds ",
                            MacroLimits.MaxExpandedLines.ToString(CultureInfo.InvariantCulture),
                            " generated lines."),
                        provenance.DefinitionSite,
                        provenance);
                    _aborted = true;
                    return;
                }

                _output.Insert(before, label);
                _generatedLines++;
                return;
            }

            var merged = LineNode.FromParts(
                symbol ?? first.Line.Symbol,
                first.Line.Statements,
                JoinComments(comment, first.Line.Comment),
                first.Line.Location,
                first.Line.OriginalText);
            _output[before] = ExpandedLineNode.FromParts(merged, first.Provenance);
        }

        private static string? JoinComments(string? siteComment, string? lineComment)
        {
            if (siteComment is null)
            {
                return lineComment;
            }

            if (lineComment is null)
            {
                return siteComment;
            }

            return string.Concat(siteComment, " ", lineComment);
        }

        private void TryEmitGenerated(ExpandedLineNode node)
        {
            if (_generatedLines >= MacroLimits.MaxExpandedLines)
            {
                FailWorkOverflow(
                    string.Concat(
                        "expansion exceeds ",
                        MacroLimits.MaxExpandedLines.ToString(CultureInfo.InvariantCulture),
                        " generated lines."),
                    node.Provenance.DefinitionSite,
                    node.Provenance);
                _aborted = true;
                return;
            }

            _output.Add(node);
            _generatedLines++;
        }

        private void FailStrayEnd(LineProvenance provenance, LineNode line, MacroDirectiveKind kind)
        {
            var detail = kind == MacroDirectiveKind.Endm
                ? "ENDM has no open MACRO or REPT."
                : "EXITM is outside any macro or repeat scope.";
            Fail(
                SyntaxErrorCode,
                string.Concat(SyntaxErrorMessage, ": ", detail),
                line.Location,
                provenance);
            EmitStraySymbol(line, provenance);
        }

        private void FailMulti(LineProvenance provenance, LineNode line, string detail)
        {
            var column = line.Statements[1].Column;
            var location = new SourceLocation(line.Location.SourceName, line.Location.Line, column);
            Fail(
                MultiStatementCode,
                string.Concat(MultiStatementMessage, ": ", detail),
                location,
                provenance);
        }

        private void FailWorkOverflow(string detail, SourceLocation location, LineProvenance provenance) =>
            Fail(MacroWorkOverflowCode, string.Concat(MacroWorkOverflowMessage, ": ", detail), location, provenance);

        private void FailCycle(MacroDefinition definition, SourceLocation location, LineProvenance provenance)
        {
            var chain = new StringBuilder();
            for (var index = 0; index < _macroStack.Count; index++)
            {
                if (index != 0)
                {
                    chain.Append(" -> ");
                }

                AppendLink(chain, _macroStack[index].Name, _macroStack[index].CallLocation);
            }

            if (_macroStack.Count != 0)
            {
                chain.Append(" -> ");
            }

            AppendLink(chain, definition.Name, location);
            Fail(
                MacroCycleCode,
                string.Concat(
                    MacroCycleMessage,
                    ": ",
                    chain.ToString(),
                    " repeats an in-progress expansion with identical arguments."),
                location,
                provenance);
        }

        private static void AppendLink(StringBuilder chain, string name, SourceLocation call)
        {
            chain.Append(name);
            chain.Append(" at ");
            chain.Append(call.SourceName);
            chain.Append(':');
            chain.Append(call.Line.ToString(CultureInfo.InvariantCulture));
            chain.Append(':');
            chain.Append(call.Column.ToString(CultureInfo.InvariantCulture));
        }

        private void Fail(string code, string message, SourceLocation location, LineProvenance provenance) =>
            _diagnostics.Add(ProvenanceDiagnostic.FromParts(new Diagnostic(Code(code), location, message), provenance));

        private LineProvenance ScopeLineProvenance(Scope scope, SourceLocation definitionLocation) =>
            scope.BaseProvenance.WithExpansion(ExpansionFrame.FromParts(
                scope.Kind,
                scope.ExpansionId,
                scope.DefinitionId,
                scope.Name,
                scope.CallLocation,
                definitionLocation));

        private ExpansionId NextExpansionId()
        {
            var next = new ExpansionId(_nextExpansionId);
            _nextExpansionId++;
            return next;
        }

        private sealed class StackEntry
        {
            internal StackEntry(
                MacroDefinitionId definitionId,
                string name,
                IReadOnlyList<string> actuals,
                SourceLocation callLocation)
            {
                DefinitionId = definitionId;
                Name = name;
                Actuals = actuals;
                CallLocation = callLocation;
            }

            internal MacroDefinitionId DefinitionId { get; }

            internal string Name { get; }

            internal IReadOnlyList<string> Actuals { get; }

            internal SourceLocation CallLocation { get; }
        }

        private sealed class Scope
        {
            internal Scope(
                ExpansionKind kind,
                MacroDefinitionId definitionId,
                ExpansionId expansionId,
                string name,
                SourceLocation callLocation,
                int depth,
                LineProvenance baseProvenance)
            {
                Kind = kind;
                DefinitionId = definitionId;
                ExpansionId = expansionId;
                Name = name;
                CallLocation = callLocation;
                Depth = depth;
                BaseProvenance = baseProvenance;
            }

            internal ExpansionKind Kind { get; }

            internal MacroDefinitionId DefinitionId { get; }

            internal ExpansionId ExpansionId { get; }

            internal string Name { get; }

            internal SourceLocation CallLocation { get; }

            internal int Depth { get; }

            internal LineProvenance BaseProvenance { get; }
        }

        private sealed class ScanResult
        {
            internal ScanResult(bool closed, int endExclusive, List<int> keptIndexes)
            {
                Closed = closed;
                EndExclusive = endExclusive;
                KeptIndexes = keptIndexes;
            }

            internal bool Closed { get; }

            internal int EndExclusive { get; }

            internal List<int> KeptIndexes { get; }
        }
    }
}
