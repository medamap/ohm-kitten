using System.Globalization;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Composition;

internal sealed partial class PackDrivenSessionPassEngine
{
    private const string HiddenLabelPrefix = "..__S";

    private sealed partial class PassRunner
    {
        private readonly Stack<ControlFrame> _controlStack = new();
        private int _nextHiddenLabelId = 1;

        private enum ControlFrameKind
        {
            IfBlock,
            OpenBrace,
            WhileLoop,
            UntilLoop,
            DoLoop,
        }

        private sealed class ControlFrame
        {
            public ControlFrame(
                ControlFrameKind kind,
                string startLabel,
                string nextLabel,
                string endLabel,
                string? doTargetText)
            {
                Kind = kind;
                StartLabel = startLabel;
                NextLabel = nextLabel;
                EndLabel = endLabel;
                DoTargetText = doTargetText;
            }

            public ControlFrameKind Kind { get; }

            public string StartLabel { get; }

            public string NextLabel { get; set; }

            public string EndLabel { get; }

            public bool HasElse { get; set; }

            public string? DoTargetText { get; }

            public bool IsLoop => Kind is ControlFrameKind.OpenBrace or ControlFrameKind.WhileLoop or ControlFrameKind.UntilLoop or ControlFrameKind.DoLoop;
        }

        private string AllocateHiddenLabel()
        {
            var id = _nextHiddenLabelId++;
            return string.Concat(HiddenLabelPrefix, id.ToString(CultureInfo.InvariantCulture));
        }

        private void DefineHiddenLabel(string label)
        {
            var position = IsCurrentSegmentRelocatable && _currentSegment is not null
                ? new SegmentPosition(_currentSegment.Id, checked((int)_locationCounter))
                : (SegmentPosition?)null;
            _state.HiddenLabels[label] = new HiddenLabelValue(_locationCounter, position);
        }

        private bool TryResolveHiddenLabelAddress(string label, out uint address)
        {
            if (_state.HiddenLabels.TryGetValue(label, out var hidden))
            {
                address = hidden.Address;
                return true;
            }

            if (_pass1State is not null && _pass1State.HiddenLabels.TryGetValue(label, out hidden))
            {
                address = hidden.Address;
                return true;
            }

            address = 0;
            return false;
        }

        private bool IsRelocatableHiddenLabel(string label) =>
            TryGetHiddenLabel(label, out var hidden) && hidden.RelocatablePosition.HasValue;

        private bool TryGetHiddenLabel(string label, out HiddenLabelValue hidden)
        {
            if (_state.HiddenLabels.TryGetValue(label, out hidden))
            {
                return true;
            }

            if (_pass1State is not null && _pass1State.HiddenLabels.TryGetValue(label, out hidden))
            {
                return true;
            }

            hidden = default;
            return false;
        }

        private CpuBranchPolicy ResolveEffectiveBranchPolicy(bool isLoop) =>
            _branchPolicy switch
            {
                CpuBranchPolicy.Absolute => CpuBranchPolicy.Absolute,
                CpuBranchPolicy.Relative => CpuBranchPolicy.Relative,
                // $JMP (default): non-loop statements use relative (PE/PO/M/P still structurally fall back to absolute);
                // loops use Automatic so out-of-range relative branches fall back to absolute (manual L1208/L1780).
                _ => isLoop ? CpuBranchPolicy.Automatic : CpuBranchPolicy.Relative,
            };

        private int HandleStructuredStatement(
            LineNode line,
            int statementIndex,
            StructuredStatementNode node,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            // Minimal fixture packs without a lowering table preserve pre-OHM-0051 behavior
            // while still enforcing EXIT loop context.
            if (_pack.LoweringRules.Count == 0)
            {
                if (node.Kind == StructuredStatementKind.IfLine
                    && TryExecuteConditionalCallOrJp(line, statementIndex, node, loc, provenance, lineBytes, out var consumedIf))
                {
                    return consumedIf;
                }

                TrackControlStackWithoutLowering(node, loc, provenance);
                return 1;
            }

            switch (node.Kind)
            {
                case StructuredStatementKind.IfLine:
                    return HandleIfLine(line, statementIndex, node, loc, provenance, lineBytes);

                case StructuredStatementKind.IfBlock:
                    HandleIfBlock(node, loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.ElseIfBlock:
                case StructuredStatementKind.ElseIfLine:
                    HandleElseIf(node, loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.Else:
                case StructuredStatementKind.ElseLine:
                    HandleElse(loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.EndIf:
                    HandleEndIf();
                    return 1;

                case StructuredStatementKind.OpenBrace:
                    HandleOpenBrace(line, statementIndex, node, loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.WhileLoop:
                    HandlePreTestLoop(node, isUntil: false, loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.UntilLoop:
                    HandlePreTestLoop(node, isUntil: true, loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.DoLoop:
                    HandleDoLoop(node, loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.CloseBrace:
                    HandleCloseBrace(node, loc, provenance, lineBytes);
                    return 1;

                case StructuredStatementKind.Exit:
                    HandleExit(loc, provenance, lineBytes);
                    return 1;

                default:
                    return 1;
            }
        }

        private void TrackControlStackWithoutLowering(StructuredStatementNode node, SourceLocation loc, LineProvenance provenance)
        {
            switch (node.Kind)
            {
                case StructuredStatementKind.IfBlock:
                    _controlStack.Push(new ControlFrame(ControlFrameKind.IfBlock, string.Empty, string.Empty, string.Empty, null));
                    break;
                case StructuredStatementKind.EndIf:
                    if (_controlStack.Count > 0 && _controlStack.Peek().Kind == ControlFrameKind.IfBlock)
                    {
                        _controlStack.Pop();
                    }
                    break;
                case StructuredStatementKind.OpenBrace:
                    _controlStack.Push(new ControlFrame(ControlFrameKind.OpenBrace, string.Empty, string.Empty, string.Empty, null));
                    break;
                case StructuredStatementKind.WhileLoop:
                    _controlStack.Push(new ControlFrame(ControlFrameKind.WhileLoop, string.Empty, string.Empty, string.Empty, null));
                    break;
                case StructuredStatementKind.UntilLoop:
                    _controlStack.Push(new ControlFrame(ControlFrameKind.UntilLoop, string.Empty, string.Empty, string.Empty, null));
                    break;
                case StructuredStatementKind.DoLoop:
                    _controlStack.Push(new ControlFrame(ControlFrameKind.DoLoop, string.Empty, string.Empty, string.Empty, null));
                    break;
                case StructuredStatementKind.CloseBrace:
                    if (_controlStack.Count > 0 && _controlStack.Peek().IsLoop)
                    {
                        _controlStack.Pop();
                    }
                    break;
                case StructuredStatementKind.Exit:
                    if (!TryFindInnermostLoop(out _))
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(CantExitCode, loc, "Can't EXIT: EXIT is outside any loop."), provenance);
                    }
                    break;
            }
        }

        private int HandleIfLine(
            LineNode line,
            int statementIndex,
            StructuredStatementNode node,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            if (TryExecuteConditionalCallOrJp(line, statementIndex, node, loc, provenance, lineBytes, out var consumedTail))
            {
                return consumedTail;
            }

            if (node.Condition is null)
            {
                return 1;
            }

            var operand = node.OperandText;
            var hasFollowing = statementIndex + 1 < line.Statements.Count;

            // Form 1: IF <cond> THEN <body1> [ELSE <body2>] [: <more-stmts>...]
            if (TrySplitThenClause(operand, out _, out var afterThen))
            {
                if (TrySplitInlineElse(afterThen, out var thenBody, out var elseBody))
                {
                    var elseLabel = AllocateHiddenLabel();
                    var endLabel = AllocateHiddenLabel();
                    EmitConditionBranch(node.Condition, string.Empty, elseLabel, branchOnTrue: false, isLoop: false, loc, provenance, lineBytes);
                    if (thenBody.Length > 0)
                    {
                        ExecuteInlineSubStatement(thenBody, loc.Column, line.Location, provenance, lineBytes);
                    }

                    EmitUnconditionalBranch(endLabel, isLoop: false, loc, provenance, lineBytes);
                    DefineHiddenLabel(elseLabel);
                    if (elseBody.Length > 0)
                    {
                        ExecuteInlineSubStatement(elseBody, loc.Column, line.Location, provenance, lineBytes);
                    }

                    for (var s = statementIndex + 1; s < line.Statements.Count && !_ended && !_bridge.AbortedByBatchStop; s++)
                    {
                        var c = ExecuteStatement(line, s, provenance, lineBytes);
                        if (c > 1) s += c - 1;
                    }

                    DefineHiddenLabel(endLabel);
                    return line.Statements.Count - statementIndex;
                }

                var skipLabel = AllocateHiddenLabel();
                EmitConditionBranch(node.Condition, string.Empty, skipLabel, branchOnTrue: false, isLoop: false, loc, provenance, lineBytes);
                if (afterThen.Length > 0)
                {
                    ExecuteInlineSubStatement(afterThen, loc.Column, line.Location, provenance, lineBytes);
                }

                for (var s = statementIndex + 1; s < line.Statements.Count && !_ended && !_bridge.AbortedByBatchStop; s++)
                {
                    var c = ExecuteStatement(line, s, provenance, lineBytes);
                    if (c > 1) s += c - 1;
                }

                DefineHiddenLabel(skipLabel);
                return line.Statements.Count - statementIndex;
            }

            // Form 2: IF <cond> : <stmt1> [: <stmt2>...]
            if (hasFollowing)
            {
                var skipLabel = AllocateHiddenLabel();
                EmitConditionBranch(node.Condition, string.Empty, skipLabel, branchOnTrue: false, isLoop: false, loc, provenance, lineBytes);
                for (var s = statementIndex + 1; s < line.Statements.Count && !_ended && !_bridge.AbortedByBatchStop; s++)
                {
                    var c = ExecuteStatement(line, s, provenance, lineBytes);
                    if (c > 1) s += c - 1;
                }

                DefineHiddenLabel(skipLabel);
                return line.Statements.Count - statementIndex;
            }

            // Form 3: IF <cond> <action> (JR nn / JP nn / CALL nn / RET / EXIT / inline stmt)
            if (TrySplitInlineIfAction(operand, out var actionText) && actionText.Length > 0)
            {
                if (string.Equals(actionText, "EXIT", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryFindInnermostLoop(out var loopFrame) || loopFrame is null)
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(CantExitCode, loc, "Can't EXIT: EXIT is outside any loop."), provenance);
                        return 1;
                    }

                    EmitConditionBranch(node.Condition, loopFrame.EndLabel, string.Empty, branchOnTrue: true, isLoop: true, loc, provenance, lineBytes);
                    return 1;
                }

                var skipLabel = AllocateHiddenLabel();
                EmitConditionBranch(node.Condition, string.Empty, skipLabel, branchOnTrue: false, isLoop: false, loc, provenance, lineBytes);
                ExecuteInlineSubStatement(actionText, loc.Column, line.Location, provenance, lineBytes);
                DefineHiddenLabel(skipLabel);
                return 1;
            }

            return 1;
        }

        private void HandleIfBlock(StructuredStatementNode node, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            var nextLabel = AllocateHiddenLabel();
            var endLabel = AllocateHiddenLabel();
            if (node.Condition is not null)
            {
                EmitConditionBranch(node.Condition, string.Empty, nextLabel, branchOnTrue: false, isLoop: false, loc, provenance, lineBytes);
            }

            _controlStack.Push(new ControlFrame(ControlFrameKind.IfBlock, string.Empty, nextLabel, endLabel, null));
        }

        private void HandleElseIf(StructuredStatementNode node, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            if (_controlStack.Count == 0 || _controlStack.Peek().Kind != ControlFrameKind.IfBlock)
            {
                return;
            }

            var frame = _controlStack.Peek();
            EmitUnconditionalBranch(frame.EndLabel, isLoop: false, loc, provenance, lineBytes);
            DefineHiddenLabel(frame.NextLabel);
            var nextLabel = AllocateHiddenLabel();
            frame.NextLabel = nextLabel;
            if (node.Condition is not null)
            {
                EmitConditionBranch(node.Condition, string.Empty, nextLabel, branchOnTrue: false, isLoop: false, loc, provenance, lineBytes);
            }
        }

        private void HandleElse(SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            if (_controlStack.Count == 0 || _controlStack.Peek().Kind != ControlFrameKind.IfBlock)
            {
                return;
            }

            var frame = _controlStack.Peek();
            EmitUnconditionalBranch(frame.EndLabel, isLoop: false, loc, provenance, lineBytes);
            DefineHiddenLabel(frame.NextLabel);
            frame.HasElse = true;
        }

        private void HandleEndIf()
        {
            if (_controlStack.Count == 0 || _controlStack.Peek().Kind != ControlFrameKind.IfBlock)
            {
                return;
            }

            var frame = _controlStack.Pop();
            if (!frame.HasElse)
            {
                DefineHiddenLabel(frame.NextLabel);
            }

            DefineHiddenLabel(frame.EndLabel);
        }

        private void HandleOpenBrace(
            LineNode line,
            int statementIndex,
            StructuredStatementNode node,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            var startLabel = AllocateHiddenLabel();
            var endLabel = AllocateHiddenLabel();
            DefineHiddenLabel(startLabel);
            _controlStack.Push(new ControlFrame(ControlFrameKind.OpenBrace, startLabel, string.Empty, endLabel, null));

            // Inline body on the same statement after `{` / `[`, e.g. `[ INC A` from `[ INC A:SBC HL,DE ] UNTIL C`
            var body = node.OperandText.Trim(' ', '\t');
            if (body.Length > 0)
            {
                if (TrySplitEmbeddedCloser(body, out var leading, out var closer))
                {
                    if (leading.Length > 0)
                    {
                        ExecuteInlineSubStatement(leading, loc.Column, line.Location, provenance, lineBytes);
                    }

                    if (!_bridge.AbortedByBatchStop)
                    {
                        ExecuteInlineSubStatement(closer, loc.Column, line.Location, provenance, lineBytes);
                    }
                }
                else
                {
                    ExecuteInlineSubStatement(body, loc.Column, line.Location, provenance, lineBytes);
                }
            }
        }

        private void HandlePreTestLoop(
            StructuredStatementNode node,
            bool isUntil,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            var startLabel = AllocateHiddenLabel();
            var endLabel = AllocateHiddenLabel();
            DefineHiddenLabel(startLabel);
            if (node.Condition is not null)
            {
                if (isUntil)
                {
                    // UNTIL cond { ... }: exit when cond is true
                    EmitConditionBranch(node.Condition, endLabel, string.Empty, branchOnTrue: true, isLoop: true, loc, provenance, lineBytes);
                }
                else
                {
                    // WHILE cond { ... }: exit when cond is false
                    EmitConditionBranch(node.Condition, string.Empty, endLabel, branchOnTrue: false, isLoop: true, loc, provenance, lineBytes);
                }
            }

            _controlStack.Push(new ControlFrame(
                isUntil ? ControlFrameKind.UntilLoop : ControlFrameKind.WhileLoop,
                startLabel,
                string.Empty,
                endLabel,
                null));
        }

        private void HandleDoLoop(StructuredStatementNode node, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            var raw = StripTrailingOpenDelimiter(node.OperandText);
            var comma = FindTopLevelComma(raw);
            string regText;
            string? initText = null;
            if (comma >= 0)
            {
                regText = raw.Substring(0, comma).Trim(' ', '\t');
                initText = raw.Substring(comma + 1).Trim(' ', '\t');
            }
            else
            {
                regText = raw.Trim(' ', '\t');
            }

            if (regText.Length == 0)
            {
                _bridge.ReportDiagnostic(new Diagnostic(PackSchemaCode, loc, "DO loop requires a counter register or memory operand."), provenance);
                var s0 = AllocateHiddenLabel();
                var e0 = AllocateHiddenLabel();
                DefineHiddenLabel(s0);
                _controlStack.Push(new ControlFrame(ControlFrameKind.DoLoop, s0, string.Empty, e0, null));
                return;
            }

            if (!string.IsNullOrWhiteSpace(initText))
            {
                EmitDoInitialization(regText, initText, loc, provenance, lineBytes);
            }

            var startLabel = AllocateHiddenLabel();
            var endLabel = AllocateHiddenLabel();
            DefineHiddenLabel(startLabel);
            _controlStack.Push(new ControlFrame(ControlFrameKind.DoLoop, startLabel, string.Empty, endLabel, regText));
        }

        private void EmitDoInitialization(string regText, string initText, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            if (IsIndirectViaARegister(regText))
            {
                // (BC), (DE), (nn): load via A (Manual L1346)
                if (!string.Equals(initText.Trim(), "A", StringComparison.OrdinalIgnoreCase))
                {
                    HandleCpuInstruction(StatementNode.FromText(string.Concat("LD A,", initText), loc.Column), loc, provenance, lineBytes);
                }

                HandleCpuInstruction(StatementNode.FromText(string.Concat("LD ", regText, ",A"), loc.Column), loc, provenance, lineBytes);
                return;
            }

            HandleCpuInstruction(StatementNode.FromText(string.Concat("LD ", regText, ",", initText), loc.Column), loc, provenance, lineBytes);
        }

        private void HandleCloseBrace(StructuredStatementNode node, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            if (_controlStack.Count == 0 || !_controlStack.Peek().IsLoop)
            {
                return;
            }

            var frame = _controlStack.Pop();
            switch (frame.Kind)
            {
                case ControlFrameKind.OpenBrace:
                    if (node.Condition is not null)
                    {
                        var headWord = ExtractFirstWord(node.OperandText);
                        if (string.Equals(headWord, "WHILE", StringComparison.OrdinalIgnoreCase))
                        {
                            // { ... } WHILE cond: loop back when cond is true
                            EmitConditionBranch(node.Condition, frame.StartLabel, frame.EndLabel, branchOnTrue: true, isLoop: true, loc, provenance, lineBytes);
                        }
                        else if (string.Equals(headWord, "UNTIL", StringComparison.OrdinalIgnoreCase))
                        {
                            // { ... } UNTIL cond: loop back when cond is false
                            EmitConditionBranch(node.Condition, frame.EndLabel, frame.StartLabel, branchOnTrue: false, isLoop: true, loc, provenance, lineBytes);
                        }
                        else
                        {
                            EmitUnconditionalBranch(frame.StartLabel, isLoop: true, loc, provenance, lineBytes);
                        }
                    }
                    else
                    {
                        EmitUnconditionalBranch(frame.StartLabel, isLoop: true, loc, provenance, lineBytes);
                    }
                    break;

                case ControlFrameKind.WhileLoop:
                case ControlFrameKind.UntilLoop:
                    EmitUnconditionalBranch(frame.StartLabel, isLoop: true, loc, provenance, lineBytes);
                    break;

                case ControlFrameKind.DoLoop:
                    if (!string.IsNullOrWhiteSpace(frame.DoTargetText))
                    {
                        EmitDoLoopFooter(frame.DoTargetText, frame.StartLabel, loc, provenance, lineBytes);
                    }
                    break;
            }

            DefineHiddenLabel(frame.EndLabel);
        }

        private void EmitDoLoopFooter(string regText, string startLabel, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            var trimmed = regText.Trim(' ', '\t');
            var upper = trimmed.ToUpperInvariant();
            var policy = ResolveEffectiveBranchPolicy(isLoop: true);

            // DO B: DJNZ when relative and reaching; DEC B + JP NZ when $JP or $JMP fallback (OHMZ80 OBJ $31A3: 10 EF)
            if (upper == "B")
            {
                if (policy != CpuBranchPolicy.Absolute && PackHasMnemonic("DJNZ"))
                {
                    var canReach = CanRelativeBranchReach("DJNZ", startLabel);
                    if (canReach || policy == CpuBranchPolicy.Relative)
                    {
                        HandleCpuInstruction(StatementNode.FromText(string.Concat("DJNZ ", startLabel), loc.Column), loc, provenance, lineBytes);
                        return;
                    }
                }

                HandleCpuInstruction(StatementNode.FromText("DEC B", loc.Column), loc, provenance, lineBytes);
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JP NZ,", startLabel), loc.Column), loc, provenance, lineBytes);
                return;
            }

            // DO IX / DO IY: Undetermined (no OBJ evidence for zero-check sequence after DEC IX/IY) -> fail-closed
            if (upper is "IX" or "IY")
            {
                _bridge.ReportDiagnostic(
                    new Diagnostic(
                        PackSchemaCode,
                        loc,
                        string.Concat("DO ", upper, " loop-end zero-check sequence is undetermined (no OBJ evidence); fail-closed.")),
                    provenance);
                return;
            }

            // DO BC / DE / HL: DEC rr ; LD A,hi ; OR lo ; JR/JP NZ,start (OHMZ80 OBJ $47E2)
            if (upper is "BC" or "DE" or "HL")
            {
                var (hi, lo) = upper switch
                {
                    "BC" => ("B", "C"),
                    "DE" => ("D", "E"),
                    _ => ("H", "L"),
                };
                HandleCpuInstruction(StatementNode.FromText(string.Concat("DEC ", upper), loc.Column), loc, provenance, lineBytes);
                HandleCpuInstruction(StatementNode.FromText(string.Concat("LD A,", hi), loc.Column), loc, provenance, lineBytes);
                HandleCpuInstruction(StatementNode.FromText(string.Concat("OR ", lo), loc.Column), loc, provenance, lineBytes);
                EmitConditionalJump("NZ", startLabel, isLoop: true, loc, provenance, lineBytes);
                return;
            }

            // DO (BC) / (DE) / (nn): LD A,mem ; DEC A ; LD mem,A ; JR/JP NZ,start
            if (IsIndirectViaARegister(trimmed))
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("LD A,", trimmed), loc.Column), loc, provenance, lineBytes);
                HandleCpuInstruction(StatementNode.FromText("DEC A", loc.Column), loc, provenance, lineBytes);
                HandleCpuInstruction(StatementNode.FromText(string.Concat("LD ", trimmed, ",A"), loc.Column), loc, provenance, lineBytes);
                EmitConditionalJump("NZ", startLabel, isLoop: true, loc, provenance, lineBytes);
                return;
            }

            // DO A, C, D, E, H, L, (HL), (IX+d), (IY+d), IXH, IXL, IYH, IYL: DEC reg ; JR/JP NZ,start
            HandleCpuInstruction(StatementNode.FromText(string.Concat("DEC ", trimmed), loc.Column), loc, provenance, lineBytes);
            EmitConditionalJump("NZ", startLabel, isLoop: true, loc, provenance, lineBytes);
        }

        private void HandleExit(SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            if (!TryFindInnermostLoop(out var loopFrame) || loopFrame is null)
            {
                _bridge.ReportDiagnostic(new Diagnostic(CantExitCode, loc, "Can't EXIT: EXIT is outside any loop."), provenance);
                return;
            }

            EmitUnconditionalBranch(loopFrame.EndLabel, isLoop: true, loc, provenance, lineBytes);
        }

        private bool TryFindInnermostLoop(out ControlFrame? loopFrame)
        {
            foreach (var frame in _controlStack)
            {
                if (frame.IsLoop)
                {
                    loopFrame = frame;
                    return true;
                }
            }

            loopFrame = null;
            return false;
        }

        private void EmitUnconditionalBranch(string targetSymbol, bool isLoop, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            var policy = ResolveEffectiveBranchPolicy(isLoop);
            if (policy == CpuBranchPolicy.Absolute)
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", targetSymbol), loc.Column), loc, provenance, lineBytes);
                return;
            }

            if (policy == CpuBranchPolicy.Relative)
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JR ", targetSymbol), loc.Column), loc, provenance, lineBytes);
                return;
            }

            // Automatic ($JMP loop): use JR when reaching, fall back to JP when out of range
            if (CanRelativeBranchReach("JR", targetSymbol))
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JR ", targetSymbol), loc.Column), loc, provenance, lineBytes);
            }
            else
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", targetSymbol), loc.Column), loc, provenance, lineBytes);
            }
        }

        private void EmitConditionalJump(string cc, string targetSymbol, bool isLoop, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            var policy = ResolveEffectiveBranchPolicy(isLoop);
            if (policy == CpuBranchPolicy.Absolute)
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", cc, ",", targetSymbol), loc.Column), loc, provenance, lineBytes);
                return;
            }

            if (policy == CpuBranchPolicy.Relative)
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JR ", cc, ",", targetSymbol), loc.Column), loc, provenance, lineBytes);
                return;
            }

            if (CanRelativeBranchReach("JR", targetSymbol))
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JR ", cc, ",", targetSymbol), loc.Column), loc, provenance, lineBytes);
            }
            else
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", cc, ",", targetSymbol), loc.Column), loc, provenance, lineBytes);
            }
        }

        private bool CanRelativeBranchReach(string branchMnemonic, string targetSymbol)
        {
            if (!TryFindBranchRule(branchMnemonic, out var range) || range is null)
            {
                return false;
            }

            if (!TryResolveHiddenLabelAddress(targetSymbol, out var targetAddr))
            {
                // Unresolved forward reference on Pass 1: assume relative reaches unless Pass 2 proves otherwise.
                return true;
            }

            var disp = unchecked((int)targetAddr) - unchecked((int)(_locationCounter + 2));
            return range.Reaches(disp);
        }

        private void EmitConditionBranch(
            ExpressionNode condition,
            string trueLabel,
            string falseLabel,
            bool branchOnTrue,
            bool isLoop,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            if (condition.Kind == ExpressionNodeKind.BinaryOperation
                && string.Equals(condition.OperatorToken, "OR", StringComparison.OrdinalIgnoreCase))
            {
                if (!branchOnTrue)
                {
                    // Jump to falseLabel if (left OR right) is false:
                    // if left is true -> jump to bodyLabel; else test right -> if false jump to falseLabel; bodyLabel:
                    var bodyLabel = AllocateHiddenLabel();
                    EmitConditionBranch(condition.Left!, bodyLabel, falseLabel, branchOnTrue: true, isLoop, loc, provenance, lineBytes);
                    EmitConditionBranch(condition.Right!, bodyLabel, falseLabel, branchOnTrue: false, isLoop, loc, provenance, lineBytes);
                    DefineHiddenLabel(bodyLabel);
                }
                else
                {
                    // Jump to trueLabel if (left OR right) is true:
                    EmitConditionBranch(condition.Left!, trueLabel, falseLabel, branchOnTrue: true, isLoop, loc, provenance, lineBytes);
                    EmitConditionBranch(condition.Right!, trueLabel, falseLabel, branchOnTrue: true, isLoop, loc, provenance, lineBytes);
                }

                return;
            }

            if (condition.Kind == ExpressionNodeKind.BinaryOperation
                && string.Equals(condition.OperatorToken, "AND", StringComparison.OrdinalIgnoreCase))
            {
                if (!branchOnTrue)
                {
                    // Jump to falseLabel if (left AND right) is false:
                    EmitConditionBranch(condition.Left!, trueLabel, falseLabel, branchOnTrue: false, isLoop, loc, provenance, lineBytes);
                    EmitConditionBranch(condition.Right!, trueLabel, falseLabel, branchOnTrue: false, isLoop, loc, provenance, lineBytes);
                }
                else
                {
                    // Jump to trueLabel if (left AND right) is true:
                    var skipLabel = AllocateHiddenLabel();
                    EmitConditionBranch(condition.Left!, trueLabel, skipLabel, branchOnTrue: false, isLoop, loc, provenance, lineBytes);
                    EmitConditionBranch(condition.Right!, trueLabel, skipLabel, branchOnTrue: true, isLoop, loc, provenance, lineBytes);
                    DefineHiddenLabel(skipLabel);
                }

                return;
            }

            EmitAtomicConditionBranch(
                condition,
                branchOnTrue ? trueLabel : falseLabel,
                branchOnTrue,
                isLoop,
                loc,
                provenance,
                lineBytes);
        }

        private void EmitAtomicConditionBranch(
            ExpressionNode condition,
            string targetSymbol,
            bool branchOnTrue,
            bool isLoop,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            if (!EnsureOrg(loc, provenance))
            {
                return;
            }

            if (!TryTranslateCondition(condition, loc, provenance, out var cpuCondition) || cpuCondition is null)
            {
                return;
            }

            var policy = ResolveEffectiveBranchPolicy(isLoop);
            var targetAddress = TryResolveHiddenLabelAddress(targetSymbol, out var resolvedAddr)
                ? unchecked((int)resolvedAddr)
                : unchecked((int)_locationCounter);

            var branchCount = CountExpectedBranches(cpuCondition);
            var branchLabels = new string[branchCount];
            for (var i = 0; i < branchCount; i++)
            {
                branchLabels[i] = AllocateHiddenLabel();
            }

            var fallThroughLabel = AllocateHiddenLabel();
            var site = new PackLoweringSite(
                provenance,
                unchecked((int)_locationCounter),
                targetAddress,
                targetSymbol,
                branchLabels,
                branchOnTrue,
                fallThroughLabel);

            var result = _engine._packConditionLowering.Lower(cpuCondition, policy, _pack, _cpuState, site);
            if (result.Diagnostics.Count > 0)
            {
                foreach (var diag in result.Diagnostics)
                {
                    var localized = diag.Location.HasValue ? diag : new Diagnostic(diag.Code, loc, diag.Message);
                    _bridge.ReportDiagnostic(localized, provenance);
                    if (_bridge.AbortedByBatchStop) return;
                }

                return;
            }

            var branchPos = 0;
            for (var i = 0; i < result.Steps.Count; i++)
            {
                var stepNode = result.Steps[i];
                if (_pack.TryFindInstruction(stepNode.Reference, out var def)
                    && def is not null
                    && (AsciiMnemonic.Equals(def.Mnemonic, "JR") || AsciiMnemonic.Equals(def.Mnemonic, "JP")))
                {
                    if (branchPos < branchLabels.Length)
                    {
                        DefineHiddenLabel(branchLabels[branchPos]);
                    }

                    branchPos++;
                }

                ExecuteInstructionNode(stepNode, loc, provenance, lineBytes);
                if (_bridge.AbortedByBatchStop)
                {
                    return;
                }
            }

            DefineHiddenLabel(fallThroughLabel);
        }

        private int CountExpectedBranches(CpuConditionNode condition)
        {
            // Find the first matching rule's branch position count so PackLoweringSite supplies the exact count.
            for (var i = 0; i < _pack.LoweringRules.Count; i++)
            {
                var rule = _pack.LoweringRules[i];
                if (rule is null) continue;
                var trig = rule.Trigger;
                if (condition.IsOperator && trig.Kind == ConditionLoweringTriggerKind.Comparison && trig.Operator == condition.Operator)
                {
                    var left = condition.Operands[0];
                    if (!left.IsOperator && left.Term is not null)
                    {
                        var leftName = left.Term.Kind switch
                        {
                            CpuConditionTermKind.Name => left.Term.Name,
                            CpuConditionTermKind.PreDecrement => left.Term.Name,
                            CpuConditionTermKind.PreIncrement => left.Term.Name,
                            _ => null,
                        };
                        var leftMod = left.Term.Kind switch
                        {
                            CpuConditionTermKind.PreDecrement => ConditionLoweringLeftModifier.PreDecrement,
                            CpuConditionTermKind.PreIncrement => ConditionLoweringLeftModifier.PreIncrement,
                            _ => ConditionLoweringLeftModifier.None,
                        };
                        if (leftMod == trig.LeftModifier
                            && ((trig.LeftMemoryForm is not null && string.Equals(trig.LeftMemoryForm, left.Term.MemoryForm, StringComparison.OrdinalIgnoreCase))
                                || (trig.LeftMemoryForm is null && leftName is not null && trig.LeftFixedRegister is not null && AsciiMnemonic.Equals(trig.LeftFixedRegister, leftName))))
                        {
                            var right = condition.Operands[1];
                            var rightMatches = trig.RightKind switch
                            {
                                ConditionLoweringRightKind.ZeroLiteral => right.Term?.Kind == CpuConditionTermKind.Number
                                    && right.Term.Number == 0
                                    && right.Term.Literal is { IsSourceLiteral: true, Radix: 10, Digits: 1, HasPrefix: false, HasSuffix: false, OriginalText: "0" },
                                ConditionLoweringRightKind.Immediate => right.Term?.Kind == CpuConditionTermKind.Number,
                                ConditionLoweringRightKind.Register => right.Term?.Kind == CpuConditionTermKind.Name
                                    && (trig.RightFixedRegister is null || AsciiMnemonic.Equals(trig.RightFixedRegister, right.Term.Name!)),
                                _ => false,
                            };
                            if (rightMatches)
                            {
                                var branches = 0;
                                for (var s = 0; s < rule.CheckSteps.Count; s++)
                                {
                                    if (rule.CheckSteps[s].IsBranch) branches++;
                                }

                                return branches == 0 ? 1 : branches;
                            }
                        }
                    }
                }
            }

            return 1;
        }

        private bool TryTranslateCondition(
            ExpressionNode node,
            SourceLocation loc,
            LineProvenance provenance,
            out CpuConditionNode? translated)
        {
            translated = null;

            if (node.Kind == ExpressionNodeKind.SymbolReference)
            {
                translated = CpuConditionNode.Leaf(CpuConditionTerm.FromName(node.Name!));
                return true;
            }

            if (node.Kind == ExpressionNodeKind.BinaryOperation
                && TryMapConditionOperator(node.OperatorToken!, out var op))
            {
                if (!TryTranslateLeftTerm(node.Left!, loc, provenance, out var leftTerm, out var leftWidthBits)
                    || leftTerm is null)
                {
                    return false;
                }

                if (!TryTranslateRightTerm(node.Right!, leftWidthBits, loc, provenance, out var rightTerm)
                    || rightTerm is null)
                {
                    return false;
                }

                translated = CpuConditionNode.Operation(op, CpuConditionNode.Leaf(leftTerm), CpuConditionNode.Leaf(rightTerm));
                return true;
            }

            _bridge.ReportDiagnostic(new Diagnostic(PackSchemaCode, loc, "Unsupported structured condition shape; fail-closed."), provenance);
            return false;
        }

        private bool TryTranslateLeftTerm(
            ExpressionNode node,
            SourceLocation loc,
            LineProvenance provenance,
            out CpuConditionTerm? term,
            out int widthBits)
        {
            term = null;
            widthBits = 8;

            switch (node.Kind)
            {
                case ExpressionNodeKind.SymbolReference:
                    if (_pack.TryFindRegister(node.Name!, out var reg) && reg is not null)
                    {
                        widthBits = reg.WidthBits;
                    }

                    term = CpuConditionTerm.FromName(node.Name!);
                    return true;

                case ExpressionNodeKind.MemoryReference:
                    if (!TryBuildMemoryOperand(node.Operand!, out var memForm, out var memOp))
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(IllegalExpressionCode, loc, "Illegal expression: unsupported memory reference in condition."), provenance);
                        return false;
                    }

                    widthBits = 8;
                    term = CpuConditionTerm.MemoryReference(memForm, memOp!);
                    return true;

                case ExpressionNodeKind.BitTest:
                    if (!TryEvaluateExpressionNode(node.Left!, loc, provenance, out var bitVal, out _))
                    {
                        return false;
                    }

                    widthBits = 8;
                    if (node.Right!.Kind == ExpressionNodeKind.SymbolReference)
                    {
                        term = CpuConditionTerm.BitTestRegister(bitVal, node.Right.Name!);
                        return true;
                    }

                    if (node.Right.Kind == ExpressionNodeKind.MemoryReference
                        && TryBuildMemoryOperand(node.Right.Operand!, out var bitMemForm, out var bitMemOp))
                    {
                        term = CpuConditionTerm.BitTestMemory(bitVal, bitMemForm, bitMemOp!);
                        return true;
                    }

                    _bridge.ReportDiagnostic(new Diagnostic(IllegalExpressionCode, loc, "Illegal expression: invalid BIT(...) target."), provenance);
                    return false;

                case ExpressionNodeKind.UnaryOperation when string.Equals(node.OperatorToken, "DEC", StringComparison.OrdinalIgnoreCase):
                    if (node.Operand!.Kind == ExpressionNodeKind.SymbolReference)
                    {
                        if (_pack.TryFindRegister(node.Operand.Name!, out var dReg) && dReg is not null)
                        {
                            widthBits = dReg.WidthBits;
                        }

                        term = CpuConditionTerm.PreDecrementRegister(node.Operand.Name!);
                        return true;
                    }

                    if (node.Operand.Kind == ExpressionNodeKind.MemoryReference
                        && TryBuildMemoryOperand(node.Operand.Operand!, out var decMemForm, out var decMemOp))
                    {
                        widthBits = 8;
                        term = CpuConditionTerm.PreDecrementMemory(decMemForm, decMemOp!);
                        return true;
                    }

                    return false;

                case ExpressionNodeKind.UnaryOperation when string.Equals(node.OperatorToken, "INC", StringComparison.OrdinalIgnoreCase):
                    if (node.Operand!.Kind == ExpressionNodeKind.SymbolReference)
                    {
                        if (_pack.TryFindRegister(node.Operand.Name!, out var iReg) && iReg is not null)
                        {
                            widthBits = iReg.WidthBits;
                        }

                        term = CpuConditionTerm.PreIncrementRegister(node.Operand.Name!);
                        return true;
                    }

                    if (node.Operand.Kind == ExpressionNodeKind.MemoryReference
                        && TryBuildMemoryOperand(node.Operand.Operand!, out var incMemForm, out var incMemOp))
                    {
                        widthBits = 8;
                        term = CpuConditionTerm.PreIncrementMemory(incMemForm, incMemOp!);
                        return true;
                    }

                    return false;

                default:
                    _bridge.ReportDiagnostic(new Diagnostic(PackSchemaCode, loc, "Unsupported left operand in structured condition; fail-closed."), provenance);
                    return false;
            }
        }

        private bool TryTranslateRightTerm(
            ExpressionNode node,
            int leftWidthBits,
            SourceLocation loc,
            LineProvenance provenance,
            out CpuConditionTerm? term)
        {
            term = null;

            if (node.Kind == ExpressionNodeKind.SymbolReference
                && _pack.TryFindRegister(node.Name!, out _))
            {
                term = CpuConditionTerm.FromName(node.Name!);
                return true;
            }

            if (node.Kind == ExpressionNodeKind.NumericLiteral && node.Literal.HasValue)
            {
                var lit = node.Literal.Value;
                var cpuLit = ToCpuOperandLiteral(lit);
                term = CpuConditionTerm.FromNumber(lit.Value, cpuLit);
                return true;
            }

            if (!TryEvaluateExpressionNode(node, loc, provenance, out var value, out var resolved))
            {
                return false;
            }

            if (!resolved)
            {
                // Pass 1 forward reference in condition immediate: use placeholder 1 (non-zero so zero-literal optimization never fires)
                term = CpuConditionTerm.FromNumber(1u);
                return true;
            }

            // Normalize negative signed literals (e.g. IF A=-128 THEN A=-127) to the comparison width's unsigned representation.
            var signed = unchecked((int)value);
            if (signed < 0)
            {
                if (leftWidthBits == 8 && signed >= -128)
                {
                    value = (uint)(signed & 0xFF);
                }
                else if (leftWidthBits == 16 && signed >= -32768)
                {
                    value = (uint)(signed & 0xFFFF);
                }
            }

            term = CpuConditionTerm.FromNumber(value);
            return true;
        }

        private bool TryEvaluateExpressionNode(
            ExpressionNode exprNode,
            SourceLocation loc,
            LineProvenance provenance,
            out uint value,
            out bool resolved)
        {
            value = 0;
            resolved = false;
            _resolver.SetSite(loc, provenance);
            var ctx = new ExpressionEvaluationContext(_locationCounter, _resolver, (uint)loc.Line);
            var eval = _engine._expressionEvaluator.Evaluate(exprNode, ctx);
            if (!_resolver.Dependency(exprNode, CurrentDependency).IsAbsolute)
            {
                _bridge.ReportDiagnostic(new Diagnostic(IllegalExpressionCode, loc, RelocationError), provenance);
                return false;
            }
            if (eval.IsError)
            {
                var err = eval.Error;
                var code = DiagnosticCode.TryCreate(err.Code, out var dc) ? dc : IllegalExpressionCode;
                _bridge.ReportDiagnostic(new Diagnostic(code, loc, err.Message), provenance);
                return false;
            }

            if (!eval.IsResolved)
            {
                if (_request.PassNumber == 2)
                {
                    _bridge.ReportDiagnostic(new Diagnostic(IllegalExpressionCode, loc, "Illegal expression: unresolved symbol in condition."), provenance);
                    return false;
                }

                return true;
            }

            value = eval.Value;
            resolved = true;
            return true;
        }

        private bool TryBuildMemoryOperand(ExpressionNode addrNode, out string form, out CpuOperand? operand)
        {
            form = string.Empty;
            operand = null;

            if (addrNode.Kind == ExpressionNodeKind.SymbolReference)
            {
                var u = addrNode.Name!.ToUpperInvariant();
                if (u is "HL" or "BC" or "DE")
                {
                    form = string.Concat("(", u, ")");
                    operand = CpuOperand.Expression(form);
                    return true;
                }

                if (u is "IX" or "IY")
                {
                    form = string.Concat("(", u, "+d)");
                    operand = CpuOperand.Expression(string.Concat("(", u, "+0)"));
                    return true;
                }
            }

            if (addrNode.Kind == ExpressionNodeKind.BinaryOperation
                && (addrNode.OperatorToken == "+" || addrNode.OperatorToken == "-")
                && addrNode.Left!.Kind == ExpressionNodeKind.SymbolReference)
            {
                var u = addrNode.Left.Name!.ToUpperInvariant();
                if (u is "IX" or "IY")
                {
                    form = string.Concat("(", u, "+d)");
                    operand = CpuOperand.Expression(string.Concat("(", RenderExpressionText(addrNode), ")"));
                    return true;
                }
            }

            form = "(nn)";
            operand = CpuOperand.Expression(string.Concat("(", RenderExpressionText(addrNode), ")"));
            return true;
        }

        private static string RenderExpressionText(ExpressionNode node) =>
            node.Kind switch
            {
                ExpressionNodeKind.NumericLiteral => node.Literal?.OriginalText ?? "0",
                ExpressionNodeKind.SymbolReference => node.Name ?? string.Empty,
                ExpressionNodeKind.RegisterReference => node.Name ?? string.Empty,
                ExpressionNodeKind.CurrentLocation => "$",
                ExpressionNodeKind.LineNumber => "$NO",
                ExpressionNodeKind.MemoryReference => string.Concat("(", RenderExpressionText(node.Operand!), ")"),
                ExpressionNodeKind.UnaryOperation => string.Concat(node.OperatorToken, RenderExpressionText(node.Operand!)),
                ExpressionNodeKind.BinaryOperation => string.Concat(RenderExpressionText(node.Left!), node.OperatorToken, RenderExpressionText(node.Right!)),
                _ => string.Empty,
            };

        private void ExecuteInlineSubStatement(
            string text,
            int column,
            SourceLocation lineLocation,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            var trimmed = text.Trim(' ', '\t');
            if (trimmed.Length == 0)
            {
                return;
            }

            var syntheticLine = LineNode.FromParts(
                symbol: null,
                statements: new[] { StatementNode.FromText(trimmed, column) },
                comment: null,
                location: lineLocation,
                originalText: trimmed);
            ExecuteStatement(syntheticLine, 0, provenance, lineBytes);
        }

        private static bool TryMapConditionOperator(string token, out CpuConditionOperator op)
        {
            switch (token)
            {
                case "=":
                    op = CpuConditionOperator.Equal;
                    return true;
                case "<>":
                    op = CpuConditionOperator.NotEqual;
                    return true;
                case "<":
                    op = CpuConditionOperator.Less;
                    return true;
                case "<=":
                case "=<":
                    op = CpuConditionOperator.LessOrEqual;
                    return true;
                case ">":
                    op = CpuConditionOperator.Greater;
                    return true;
                case ">=":
                case "=>":
                    op = CpuConditionOperator.GreaterOrEqual;
                    return true;
                default:
                    op = default;
                    return false;
            }
        }

        private static bool IsIndirectViaARegister(string regText)
        {
            var t = regText.Trim(' ', '\t');
            if (t.Length < 3 || t[0] != '(' || t[^1] != ')')
            {
                return false;
            }

            var inner = t.Substring(1, t.Length - 2).Trim(' ', '\t');
            var u = inner.ToUpperInvariant();
            if (u == "HL" || u.StartsWith("IX", StringComparison.Ordinal) || u.StartsWith("IY", StringComparison.Ordinal))
            {
                return false;
            }

            // (BC), (DE), (nn)
            return true;
        }

        private static string StripTrailingOpenDelimiter(string operand)
        {
            var t = operand.TrimEnd(' ', '\t');
            if (t.Length > 0 && (t[^1] == '{' || t[^1] == '['))
            {
                return t.Substring(0, t.Length - 1).Trim(' ', '\t');
            }

            return t;
        }

        private static int FindTopLevelComma(string text)
        {
            var depth = 0;
            char quote = '\0';
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (quote != '\0')
                {
                    if (c == quote) quote = '\0';
                    continue;
                }

                if (c is '"' or '\'') { quote = c; continue; }
                if (c == '(') { depth++; continue; }
                if (c == ')') { if (depth > 0) depth--; continue; }
                if (c == ',' && depth == 0) return i;
            }

            return -1;
        }

        private static string ExtractFirstWord(string text)
        {
            var i = 0;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t')) i++;
            var start = i;
            while (i < text.Length && text[i] != ' ' && text[i] != '\t') i++;
            return text.Substring(start, i - start);
        }

        private static bool TrySplitThenClause(string operand, out string beforeThen, out string afterThen)
        {
            beforeThen = string.Empty;
            afterThen = string.Empty;
            char quote = '\0';
            for (var i = 0; i <= operand.Length - 4; i++)
            {
                var c = operand[i];
                if (quote != '\0')
                {
                    if (c == quote) quote = '\0';
                    continue;
                }

                if (c is '"' or '\'') { quote = c; continue; }
                if ((i == 0 || operand[i - 1] is ' ' or '\t')
                    && string.Compare(operand, i, "THEN", 0, 4, StringComparison.OrdinalIgnoreCase) == 0
                    && (i + 4 == operand.Length || operand[i + 4] is ' ' or '\t'))
                {
                    beforeThen = operand.Substring(0, i).Trim(' ', '\t');
                    afterThen = operand.Substring(i + 4).Trim(' ', '\t');
                    return true;
                }
            }

            return false;
        }

        private static bool TrySplitInlineElse(string text, out string thenBody, out string elseBody)
        {
            thenBody = string.Empty;
            elseBody = string.Empty;
            char quote = '\0';
            for (var i = 0; i <= text.Length - 4; i++)
            {
                var c = text[i];
                if (quote != '\0')
                {
                    if (c == quote) quote = '\0';
                    continue;
                }

                if (c is '"' or '\'') { quote = c; continue; }
                if ((i > 0 && text[i - 1] is ' ' or '\t')
                    && string.Compare(text, i, "ELSE", 0, 4, StringComparison.OrdinalIgnoreCase) == 0
                    && (i + 4 == text.Length || text[i + 4] is ' ' or '\t'))
                {
                    thenBody = text.Substring(0, i).Trim(' ', '\t');
                    elseBody = text.Substring(i + 4).Trim(' ', '\t');
                    return true;
                }
            }

            return false;
        }

        private static bool TrySplitInlineIfAction(string operand, out string actionText)
        {
            actionText = string.Empty;
            var trimmed = operand.Trim(' ', '\t');
            char quote = '\0';
            var depth = 0;
            for (var i = 0; i < trimmed.Length; i++)
            {
                var c = trimmed[i];
                if (quote != '\0')
                {
                    if (c == quote) quote = '\0';
                    continue;
                }

                if (c is '"' or '\'') { quote = c; continue; }
                if (c == '(') { depth++; continue; }
                if (c == ')') { if (depth > 0) depth--; continue; }

                if (depth == 0 && (c == ' ' || c == '\t'))
                {
                    var j = i;
                    while (j < trimmed.Length && (trimmed[j] == ' ' || trimmed[j] == '\t')) j++;
                    if (j < trimmed.Length)
                    {
                        var rest = trimmed.Substring(j);
                        var firstWord = ExtractFirstWord(rest);
                        if (string.Equals(firstWord, "JR", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(firstWord, "JP", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(firstWord, "CALL", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(firstWord, "RET", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(firstWord, "EXIT", StringComparison.OrdinalIgnoreCase))
                        {
                            actionText = rest;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool TrySplitEmbeddedCloser(string statementText, out string leadingStatement, out string trailingCloser)
        {
            leadingStatement = string.Empty;
            trailingCloser = string.Empty;
            char quote = '\0';
            for (var i = 0; i < statementText.Length; i++)
            {
                var c = statementText[i];
                if (quote != '\0')
                {
                    if (c == quote) quote = '\0';
                    continue;
                }

                if (c is '"' or '\'') { quote = c; continue; }

                if (c is ']' or '}'
                    && i > 0
                    && statementText[i - 1] is ' ' or '\t'
                    && (i + 1 == statementText.Length || statementText[i + 1] is ' ' or '\t'))
                {
                    leadingStatement = statementText.Substring(0, i).Trim(' ', '\t');
                    trailingCloser = statementText.Substring(i).Trim(' ', '\t');
                    return true;
                }
            }

            return false;
        }
    }
}
