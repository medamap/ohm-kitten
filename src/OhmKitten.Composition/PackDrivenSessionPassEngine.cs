using System.Globalization;
using System.Text;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.Symbols.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Two-pass, pack-driven assembly engine wired at the composition root.
/// Connects Syntax, Symbols, and CpuAbstraction to <see cref="AssemblySession"/>
/// with zero CPU-specific hardcoding (addendum §2.2).
/// </summary>
internal sealed partial class PackDrivenSessionPassEngine : ISessionPassEngine
{
    private static readonly DiagnosticCode SyntaxErrorCode = MakeCode("OHM-SYN-001");
    private static readonly DiagnosticCode IllegalStringCode = MakeCode("OHM-SYN-003");
    private static readonly DiagnosticCode IllegalExpressionCode = MakeCode("OHM-SYN-004");
    private static readonly DiagnosticCode CommandErrorCode = MakeCode("OHM-CMD-001");
    private static readonly DiagnosticCode MissingOrgCode = MakeCode("OHM-GEN-001");
    private static readonly DiagnosticCode OutOfRangeCode = MakeCode("OHM-GEN-003");
    private static readonly DiagnosticCode RelativeErrorCode = MakeCode("OHM-GEN-004");
    private static readonly DiagnosticCode IllegalRegisterCode = MakeCode("OHM-GEN-005");
    private static readonly DiagnosticCode CantExitCode = MakeCode("OHM-STR-004");
    private static readonly DiagnosticCode PackSchemaCode = MakeCode(PackDiagnosticCodes.SchemaViolation);

    private readonly ILinker _linker;
    private readonly ICpuPackRegistry _packRegistry;
    private readonly ILineParser _lineParser;
    private readonly IDollarCommandParser _dollarCommandParser;
    private readonly IDollarCommandSourceResolver _sourceResolver;
    private readonly IMacroExpander _macroExpander;
    private readonly IConditionalFilter _conditionalFilter;
    private readonly IScopeDirectiveParser _scopeDirectiveParser;
    private readonly IPseudoInstructionParser _pseudoInstructionParser;
    private readonly IStructuredStatementParser _structuredStatementParser;
    private readonly IStructuredBlockValidator _structuredBlockValidator;
    private readonly IExpressionParser _expressionParser;
    private readonly IExpressionEvaluator _expressionEvaluator;
    private readonly IPackStatementParser _packStatementParser;
    private readonly IPackEncoder _packEncoder;
    private readonly IPackConditionLowering _packConditionLowering;

    static PackDrivenSessionPassEngine()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public PackDrivenSessionPassEngine(
        ILinker linker,
        ICpuPackRegistry packRegistry,
        ILineParser lineParser,
        IDollarCommandParser dollarCommandParser,
        IDollarCommandSourceResolver sourceResolver,
        IMacroExpander macroExpander,
        IConditionalFilter conditionalFilter,
        IScopeDirectiveParser scopeDirectiveParser,
        IPseudoInstructionParser pseudoInstructionParser,
        IStructuredStatementParser structuredStatementParser,
        IStructuredBlockValidator structuredBlockValidator,
        IExpressionParser expressionParser,
        IExpressionEvaluator expressionEvaluator,
        IPackStatementParser packStatementParser,
        IPackEncoder packEncoder,
        IPackConditionLowering packConditionLowering)
    {
        _linker = linker ?? throw new ArgumentNullException(nameof(linker));
        _packRegistry = packRegistry ?? throw new ArgumentNullException(nameof(packRegistry));
        _lineParser = lineParser ?? throw new ArgumentNullException(nameof(lineParser));
        _dollarCommandParser = dollarCommandParser ?? throw new ArgumentNullException(nameof(dollarCommandParser));
        _sourceResolver = sourceResolver ?? throw new ArgumentNullException(nameof(sourceResolver));
        _macroExpander = macroExpander ?? throw new ArgumentNullException(nameof(macroExpander));
        _conditionalFilter = conditionalFilter ?? throw new ArgumentNullException(nameof(conditionalFilter));
        _scopeDirectiveParser = scopeDirectiveParser ?? throw new ArgumentNullException(nameof(scopeDirectiveParser));
        _pseudoInstructionParser = pseudoInstructionParser ?? throw new ArgumentNullException(nameof(pseudoInstructionParser));
        _structuredStatementParser = structuredStatementParser ?? throw new ArgumentNullException(nameof(structuredStatementParser));
        _structuredBlockValidator = structuredBlockValidator ?? throw new ArgumentNullException(nameof(structuredBlockValidator));
        _expressionParser = expressionParser ?? throw new ArgumentNullException(nameof(expressionParser));
        _expressionEvaluator = expressionEvaluator ?? throw new ArgumentNullException(nameof(expressionEvaluator));
        _packStatementParser = packStatementParser ?? throw new ArgumentNullException(nameof(packStatementParser));
        _packEncoder = packEncoder ?? throw new ArgumentNullException(nameof(packEncoder));
        _packConditionLowering = packConditionLowering ?? throw new ArgumentNullException(nameof(packConditionLowering));
    }

    public SessionPassExecutionResult ExecutePass(SessionPassRequest request, ISessionRuntimeBridge bridge)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bridge);

        if (!_packRegistry.TryGet(request.Configuration.CpuId, out var pack) || pack is null)
        {
            throw new InvalidOperationException($"CPU pack '{request.Configuration.CpuId}' is not registered.");
        }

        var passState = new PassState(request.PassNumber);
        var previousState = request.PreviousPassState as PassState;
        var isPureStandard = IsPureStandardDialect(request.Configuration.DialectId);

        // 1. Load & parse source lines (resolving $INCLUDE and $CHAIN via ISourceStore)
        var loadedLines = new List<ExpandedLineNode>();
        var activeIncludeStack = new HashSet<string>(StringComparer.Ordinal);
        LoadSource(
            request.SourceStore,
            request.EntrySource,
            includeDepth: 0,
            incomingChain: null,
            activeIncludeStack,
            loadedLines,
            bridge,
            isPureStandard);

        if (bridge.AbortedByBatchStop)
        {
            return new SessionPassExecutionResult(passState);
        }

        // 2. Macro expansion (using Symbols.Domain.MacroLocalSyntax for ?n -> ..n)
        var macroResult = _macroExpander.Expand(loadedLines, SymbolsMacroLocalNamer.Instance);
        foreach (var diag in macroResult.Diagnostics)
        {
            bridge.ReportDiagnostic(diag.Diagnostic, diag.Provenance);
            if (bridge.AbortedByBatchStop)
            {
                return new SessionPassExecutionResult(passState);
            }
        }

        IReadOnlyList<ExpandedLineNode> passLines = macroResult.Lines;
        if (!isPureStandard)
        {
            // 3. Conditional assembly filtering ($IF / $IF1 / $IF2 / $ELSE / $ENDIF)
            var filterResolver = new PassSymbolResolver(passState, previousState, recordReferences: false);
            var filterContext = new ConditionalFilterContext(request.PassNumber, 0u, filterResolver);
            var filtered = _conditionalFilter.Filter(macroResult.Lines, new ConditionalEvaluator(_expressionEvaluator, filterResolver), filterContext);
            foreach (var diag in filtered.Diagnostics)
            {
                bridge.ReportDiagnostic(diag.Diagnostic, diag.Provenance);
                if (bridge.AbortedByBatchStop)
                {
                    return new SessionPassExecutionResult(passState);
                }
            }

            // 4. Structured block validation across the pass lines
            var validation = _structuredBlockValidator.Validate(filtered.Lines, _structuredStatementParser);
            foreach (var d in validation.Diagnostics)
            {
                bridge.ReportDiagnostic(d.Diagnostic, d.Provenance);
                if (bridge.AbortedByBatchStop)
                {
                    return new SessionPassExecutionResult(passState);
                }
            }

            passLines = filtered.Lines;
        }

        // 5. Execute pass statements in order
        var runner = new PassRunner(this, request, pack, passState, previousState, bridge, isPureStandard);
        runner.Run(passLines);

        // Unclosed module check at end of pass
        foreach (var unclosed in passState.ModuleTracker.CollectUnclosedModuleDiagnostics())
        {
            bridge.ReportDiagnostic(unclosed);
        }

        var sourceObject = request.PassNumber == 2 && !bridge.AbortedByBatchStop
            ? runner.BuildSourceObject()
            : null;

        if (sourceObject is not null
            && _linker.PreviewSegmentUses(new NamedSourceObject(request.EntrySource, sourceObject)) is { } warning)
        {
            bridge.ReportDiagnostic(new Diagnostic(MakeCode("OHM-LNK-061"), null, warning.Message, isWarning: true));
        }

        return new SessionPassExecutionResult(passState, runner.ListingRows, sourceObject);
    }

    public IReadOnlyList<Diagnostic> CollectUndefinedDiagnostics(ISessionPassState pass1State, ISessionPassState pass2State)
    {
        ArgumentNullException.ThrowIfNull(pass1State);
        ArgumentNullException.ThrowIfNull(pass2State);

        var p2 = (PassState)pass2State;
        var raw = p2.SymbolTable.CollectUndefinedReferenceDiagnostics();
        if (raw.Count == 0)
        {
            return raw;
        }

        // Filter out symbols explicitly declared EXTRN in this module (Linker resolves them)
        var filtered = new List<Diagnostic>(raw.Count);
        foreach (var diag in raw)
        {
            var externMatch = false;
            foreach (var ext in p2.ModuleLinkage.GetExternDeclarations())
            {
                if (diag.Message.Contains(string.Concat("'", ext.Name, "'"), StringComparison.Ordinal))
                {
                    externMatch = true;
                    break;
                }
            }

            if (!externMatch)
            {
                filtered.Add(diag);
            }
        }

        return filtered;
    }

    public IReadOnlyList<Diagnostic> CheckPhase(ISessionPassState pass1State, ISessionPassState pass2State)
    {
        ArgumentNullException.ThrowIfNull(pass1State);
        ArgumentNullException.ThrowIfNull(pass2State);

        var p1 = (PassState)pass1State;
        var p2 = (PassState)pass2State;
        return SymbolPhaseChecker.CheckPhase(p1.SymbolTable, p2.SymbolTable);
    }

    private static bool IsPureStandardDialect(string dialectId) =>
        string.Equals(dialectId, SessionOptionsMapper.PureZ80DialectId, StringComparison.OrdinalIgnoreCase);

    private void LoadSource(
        ISourceStore store,
        string sourceName,
        int includeDepth,
        LineProvenance? incomingChain,
        HashSet<string> activeIncludeStack,
        List<ExpandedLineNode> output,
        ISessionRuntimeBridge bridge,
        bool isPureStandard)
    {
        if (!store.TryGetSource(sourceName, out var text) || text is null)
        {
            bridge.ReportDiagnostic(new Diagnostic(
                CommandErrorCode,
                incomingChain?.Origin,
                string.Concat("Can't open source '", sourceName, "'.")));
            return;
        }

        if (!activeIncludeStack.Add(sourceName))
        {
            bridge.ReportDiagnostic(new Diagnostic(
                CommandErrorCode,
                incomingChain?.Origin,
                string.Concat("Can't $INCLUDE!: circular include detected for '", sourceName, "'.")));
            return;
        }

        string? pendingChainTarget = null;
        SourceLocation? pendingChainLocation = null;

        try
        {
            var rawLines = SplitLines(text);
            for (var i = 0; i < rawLines.Length; i++)
            {
                var lineNumber = i + 1;
                var lineOptions = new LineParserOptions(
                    allowMultiStatement: !isPureStandard && bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowMultiStatement),
                    allowPercentLeadingSymbols: bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols));

                var parsed = _lineParser.Parse(rawLines[i], sourceName, lineNumber, lineOptions);
                var originLoc = new SourceLocation(sourceName, lineNumber, 1);
                var provenance = incomingChain is null
                    ? LineProvenance.FromOrigin(originLoc)
                    : LineProvenance.FromParts(originLoc, incomingChain.IncludeChain, Array.Empty<ExpansionFrame>());

                foreach (var diag in parsed.Diagnostics)
                {
                    bridge.ReportDiagnostic(diag, provenance);
                    if (bridge.AbortedByBatchStop)
                    {
                        return;
                    }
                }

                // Check for $INCLUDE / $CHAIN / $SW on this line (disabled in pure Z80 mode so PassRunner diagnoses them)
                var consumedSourceDirective = false;
                if (!isPureStandard && parsed.Line.Statements.Count == 1)
                {
                    var stmt = parsed.Line.Statements[0];
                    if (_dollarCommandParser.TryParse(stmt, sourceName, lineNumber, out var cmdResult)
                        && cmdResult is not null)
                    {
                        if (cmdResult.Node.Kind == DollarCommandKind.Sw)
                        {
                            // Apply $SW immediately during loading so M/% switches affect subsequent lines
                            bridge.TryApplySourceSwitches(cmdResult.Node.OperandText);
                        }
                        else if (cmdResult.Node.Kind is DollarCommandKind.Include or DollarCommandKind.Chain)
                        {
                            consumedSourceDirective = true;
                            var stmtLoc = new SourceLocation(sourceName, lineNumber, stmt.Column);
                            if (_sourceResolver.TryResolve(
                                    cmdResult.Node,
                                    new SourceResolutionContext(includeDepth),
                                    store,
                                    stmtLoc,
                                    out var res) && res is not null)
                            {
                                foreach (var d in res.Diagnostics)
                                {
                                    bridge.ReportDiagnostic(d, provenance);
                                    if (bridge.AbortedByBatchStop)
                                    {
                                        return;
                                    }
                                }

                                if (res.Success)
                                {
                                    var targetName = UnquoteSourceName(cmdResult.Node.OperandText);
                                    if (cmdResult.Node.Kind == DollarCommandKind.Include)
                                    {
                                        // If the $INCLUDE line itself had a label, keep label-only line
                                        if (parsed.Line.HasSymbol)
                                        {
                                            var labelOnly = LineNode.FromParts(
                                                parsed.Line.Symbol,
                                                Array.Empty<StatementNode>(),
                                                parsed.Line.Comment,
                                                parsed.Line.Location,
                                                parsed.Line.OriginalText);
                                            output.Add(ExpandedLineNode.FromParts(labelOnly, provenance));
                                        }

                                        var childChain = provenance.WithInclude(IncludeFrame.FromParts(stmtLoc, targetName));
                                        LoadSource(
                                            store,
                                            targetName,
                                            includeDepth + 1,
                                            childChain,
                                            activeIncludeStack,
                                            output,
                                            bridge,
                                            isPureStandard);
                                        if (bridge.AbortedByBatchStop)
                                        {
                                            return;
                                        }
                                    }
                                    else
                                    {
                                        pendingChainTarget = targetName;
                                        pendingChainLocation = stmtLoc;
                                        break; // $CHAIN transfers control to the chained source
                                    }
                                }
                            }
                        }
                    }
                }

                if (!consumedSourceDirective)
                {
                    output.Add(ExpandedLineNode.FromParts(parsed.Line, provenance));
                }
            }
        }
        finally
        {
            activeIncludeStack.Remove(sourceName);
        }

        if (pendingChainTarget is not null && !bridge.AbortedByBatchStop)
        {
            LoadSource(
                store,
                pendingChainTarget,
                includeDepth: 0,
                incomingChain: null,
                activeIncludeStack,
                output,
                bridge,
                isPureStandard);
        }
    }

    private static string UnquoteSourceName(string operandText)
    {
        var trimmed = operandText.Trim(' ', '\t');
        if (trimmed.Length >= 2 && ((trimmed[0] == '"' && trimmed[^1] == '"') || (trimmed[0] == '\'' && trimmed[^1] == '\'')))
        {
            return trimmed[1..^1];
        }

        return trimmed;
    }

    private static string[] SplitLines(string text)
    {
        if (text.Length == 0)
        {
            return Array.Empty<string>();
        }

        var lines = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                lines.Add(text.Substring(start, i - start));
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                start = i + 1;
            }
            else if (text[i] == '\n')
            {
                lines.Add(text.Substring(start, i - start));
                start = i + 1;
            }
        }

        if (start <= text.Length)
        {
            lines.Add(text.Substring(start));
        }

        return lines.ToArray();
    }

    private static DiagnosticCode MakeCode(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"Malformed diagnostic code '{value}'.");
        }

        return code;
    }

    private readonly record struct HiddenLabelValue(uint Address, SegmentPosition? RelocatablePosition);

    private sealed class PassState : ISessionPassState
    {
        public PassState(int passNumber)
        {
            PassNumber = passNumber;
            SymbolTable = new SymbolTable();
            ModuleTracker = new ModuleTracker();
            ModuleLinkage = new ModuleLinkage();
        }

        public int PassNumber { get; }

        public SymbolTable SymbolTable { get; }

        public Dictionary<string, EquDependency> Dependencies { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ExpressionValue> AliasValues { get; } = new(StringComparer.Ordinal);

        public ModuleTracker ModuleTracker { get; }

        public ModuleLinkage ModuleLinkage { get; }

        public Dictionary<string, HiddenLabelValue> HiddenLabels { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, (string Expression, string[] Names)> ExternalEqus { get; } = new(StringComparer.Ordinal);

        public IReadOnlyList<SessionSymbolSnapshot> Symbols
        {
            get
            {
                var entries = SymbolTable.GetEntries();
                var result = new SessionSymbolSnapshot[entries.Count];
                for (var i = 0; i < entries.Count; i++)
                {
                    var e = entries[i];
                    result[i] = new SessionSymbolSnapshot(e.Name, e.Kind.ToString(), e.Value, e.ReferenceCount, e.DefinitionLocation);
                }

                return result;
            }
        }
    }

    private sealed class SymbolsMacroLocalNamer : IMacroLocalNamer
    {
        public static SymbolsMacroLocalNamer Instance { get; } = new();

        public string RewriteLocal(MacroDefinitionId definitionId, ExpansionId expansionId, string localName) =>
            MacroLocalSyntax.Rewrite(localName);
    }

    private sealed class ConditionalEvaluator(IExpressionEvaluator evaluator, PassSymbolResolver resolver) : IExpressionEvaluator
    {
        public ExpressionValue Evaluate(ExpressionNode node, ExpressionEvaluationContext context) =>
            resolver.Dependency(node).IsAbsolute
                ? evaluator.Evaluate(node, context)
                : ExpressionValue.Failure(new Error("OHM-SYN-004", RelocationError));
    }

    private const string RelocationError = "A numeric expression cannot depend on an unknown relocatable segment origin.";

    private sealed class PassSymbolResolver : ISymbolResolver
    {
        private readonly PassState _current;
        private readonly PassState? _pass1;
        private readonly bool _recordReferences;
        private SourceLocation? _currentLocation;
        private LineProvenance? _currentProvenance;

        public PassSymbolResolver(PassState current, PassState? pass1, bool recordReferences)
        {
            _current = current;
            _pass1 = pass1;
            _recordReferences = recordReferences;
        }

        public EquDependency Dependency(ExpressionNode node, EquDependency location = default) =>
            GetDependency(node, location, name =>
            {
                var key = BoundNames.GetValueOrDefault(name, name);
                return _current.Dependencies.TryGetValue(key, out var dependency)
                    ? dependency : _pass1?.Dependencies.GetValueOrDefault(key) ?? default;
            });

        // Alias slots stay zero for phase checking. Their pass coordinates are
        // addresses for fixed segments and offsets for relocatable segments.
        private static ExpressionValue Read(PassState state, string key, uint slot) =>
            state.AliasValues.TryGetValue(key, out var alias) ? alias : ExpressionValue.Resolved(slot);

        public Func<string, SourceLocation, LineProvenance, string>? Bind { get; init; }
        public Dictionary<string, string> BoundNames { get; } = new(StringComparer.Ordinal);
        public List<string> UnresolvedExternSymbols { get; } = new();

        public void SetSite(SourceLocation? location, LineProvenance? provenance)
        {
            _currentLocation = location;
            _currentProvenance = provenance;
            BoundNames.Clear();
            UnresolvedExternSymbols.Clear();
        }

        public ExpressionValue ResolveSymbol(string name)
        {
            if (Bind is not null && _currentLocation is { } location && _currentProvenance is { } provenance)
            {
                var bound = Bind(name, location, provenance);
                BoundNames[name] = bound;
                name = bound;
            }

            if (name.StartsWith(HiddenLabelPrefix, StringComparison.Ordinal))
            {
                if (_current.HiddenLabels.TryGetValue(name, out var hVal))
                {
                    return ExpressionValue.Resolved(hVal.Address);
                }

                if (_pass1 is not null && _pass1.HiddenLabels.TryGetValue(name, out hVal))
                {
                    return ExpressionValue.Resolved(hVal.Address);
                }

                return ExpressionValue.Unresolved();
            }

            var key = ResolveStorageKey(name, _current.ModuleTracker, _currentProvenance);
            if (_recordReferences)
            {
                var reference = _current.SymbolTable.Reference(key, _currentLocation);
                if (reference.IsResolved) return Read(_current, key, reference.Value);
            }

            if (TryRead(key, out var result) || (key != name && TryRead(name, out result)))
                return result;

            if (_recordReferences && (_current.ModuleLinkage.IsExtern(name) || _current.ModuleLinkage.IsExtern(key)))
                UnresolvedExternSymbols.Add(name);

            return ExpressionValue.Unresolved();
        }

        private bool TryRead(string key, out ExpressionValue result)
        {
            if (_current.SymbolTable.TryResolve(key, out var slot))
            {
                result = Read(_current, key, slot);
                return true;
            }

            if (_pass1 is not null && _pass1.SymbolTable.TryResolve(key, out slot))
            {
                result = Read(_pass1, key, slot);
                return true;
            }

            result = ExpressionValue.Unresolved();
            return false;
        }

        public bool TryResolveKnownValue(string name, out uint value)
        {
            var key = ResolveStorageKey(name, _current.ModuleTracker, _currentProvenance);
            if ((TryRead(key, out var result) || (key != name && TryRead(name, out result))) && result.IsResolved)
            {
                value = result.Value;
                return true;
            }

            value = 0;
            return false;
        }
    }

    private static string ResolveStorageKey(string writtenName, ModuleTracker modules, LineProvenance? provenance)
    {
        if (MacroLocalSyntax.TryParseRewritten(writtenName, out var localName)
            && provenance is not null
            && provenance.InnermostExpansion is { } innermost)
        {
            return new MacroLocalKey(innermost.DefinitionId, innermost.ExpansionId, localName).ToStorageKey();
        }

        var scoped = ScopedName.Parse(writtenName);
        var qualifier = GetModuleQualifier(modules);
        return scoped.ToStorageKey(qualifier);
    }

    private static string? GetModuleQualifier(ModuleTracker modules)
    {
        if (!modules.IsModuleOpen)
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(modules.CurrentModuleName)
            ? string.Concat("__mod", modules.CurrentModuleIndex.ToString(CultureInfo.InvariantCulture))
            : modules.CurrentModuleName;
    }

    private sealed class SegmentBuilder
    {
        public SegmentBuilder(SegmentId id, SegmentPlacement placement)
        {
            Id = id;
            Placement = placement;
        }

        public SegmentId Id { get; }

        public SegmentPlacement Placement { get; }

        public List<byte> Bytes { get; } = new();
    }

    private sealed partial class PassRunner
    {
        private readonly PackDrivenSessionPassEngine _engine;
        private readonly SessionPassRequest _request;
        private readonly ResolvedCpuPack _pack;
        private readonly PassState _state;
        private readonly PassState? _pass1State;
        private readonly ISessionRuntimeBridge _bridge;
        private readonly bool _isPureStandard;
        private readonly PassSymbolResolver _resolver;
        private readonly CpuAssemblyState _cpuState;
        private readonly List<SegmentBuilder> _segments = new();
        private readonly List<Fixup> _fixups = new();
        private readonly Dictionary<string, List<SegmentPosition>> _externUseSites = new(StringComparer.Ordinal);
        private readonly Dictionary<SegmentPosition, SourceLocation> _sourceMap = new();
        private readonly Dictionary<string, SegmentPosition> _labelSegmentPositions = new(StringComparer.Ordinal);
        private readonly HashSet<string> _knownSymbols = new(StringComparer.Ordinal);
        private SegmentBuilder? _currentSegment;
        private uint _locationCounter;
        private long _offsetBias;
        private bool _hasOrg;
        private bool _ended;
        private bool _listingEnabled = true;
        private CpuBranchPolicy _branchPolicy;
        private int _nextSegmentId = 1;

        public PassRunner(
            PackDrivenSessionPassEngine engine,
            SessionPassRequest request,
            ResolvedCpuPack pack,
            PassState state,
            PassState? pass1State,
            ISessionRuntimeBridge bridge,
            bool isPureStandard)
        {
            _engine = engine;
            _request = request;
            _pack = pack;
            _state = state;
            _pass1State = pass1State;
            _bridge = bridge;
            _isPureStandard = isPureStandard;
            _resolver = new PassSymbolResolver(state, pass1State, recordReferences: true)
            {
                Bind = BindReference
            };
            _cpuState = CreateInitialCpuState(pack);
            _branchPolicy = MapBranchPolicy(request.Configuration.InitialBranchPolicy);
        }

        public List<SessionListingRow> ListingRows { get; } = new();

        public void Run(IReadOnlyList<ExpandedLineNode> lines)
        {
            CollectKnownSymbols(lines);
            PruneNonRelocatableNamespaceEquExpressions();

            for (var i = 0; i < lines.Count && !_ended && !_bridge.AbortedByBatchStop; i++)
            {
                var expanded = lines[i];
                var line = expanded.Line;
                var lineStartAddress = _hasOrg && _locationCounter <= ushort.MaxValue
                    ? new Address((ushort)_locationCounter)
                    : (Address?)null;
                var lineBytes = new List<byte>();

                var isEquOrAset = IsEquOrAsetLine(line);
                if (line.HasSymbol && !isEquOrAset)
                {
                    DefineSymbol(line.Symbol!, SymbolDefinitionKind.Label, _locationCounter, line.Location, expanded.Provenance);
                }

                for (var s = 0; s < line.Statements.Count && !_ended && !_bridge.AbortedByBatchStop; s++)
                {
                    var consumed = ExecuteStatement(line, s, expanded.Provenance, lineBytes);
                    if (consumed > 1)
                    {
                        s += consumed - 1;
                    }
                }

                if (_listingEnabled)
                {
                    ListingRows.Add(new SessionListingRow(
                        line.Location.SourceName,
                        line.Location.Line,
                        line.OriginalText,
                        expanded.Provenance,
                        lineStartAddress,
                        lineBytes.Count == 0 ? ReadOnlySpan<byte>.Empty : lineBytes.ToArray(),
                    isExpanded: expanded.Provenance.HasExpansions));
                }
            }

            if (_request.PassNumber == 1)
            {
                // Forward aliases can be read before their definitions on pass two,
                // including by the conditional filter before statement execution.
                foreach (var (name, coordinate) in _state.AliasValues)
                {
                    if (!coordinate.IsResolved && !_state.ExternalEqus.ContainsKey(name)
                        && TryParseRelocation(_namespaceEquExpressions[name], out var relocation))
                    {
                        var folded = FoldFixedPosition(relocation);
                        _state.AliasValues[name] = ExpressionValue.Resolved(
                            unchecked((uint)((folded.Position?.Offset ?? 0) + folded.Addend)));
                    }
                }
            }
            else if (!_bridge.AbortedByBatchStop)
            {
                ResolveNamespaceEquValues();
            }
        }

        public SourceObject BuildSourceObject()
        {
            var segments = new List<Segment>(_segments.Count);
            foreach (var seg in _segments)
            {
                segments.Add(new Segment(seg.Id, seg.Placement, seg.Bytes.ToArray()));
            }

            var expressions = new Dictionary<string, string>(StringComparer.Ordinal);
            var publicSymbols = new List<PublicSymbol>();
            foreach (var decl in _state.ModuleLinkage.GetPublicDeclarations())
            {
                var key = decl.Name;
                // External formulas travel in fixups. Never export their pass-time placeholder.
                if (_state.ExternalEqus.ContainsKey(key)) continue;
                if (_resolvedNamespaceEquValues.TryGetValue(key, out var equValue))
                {
                    if (equValue is not SymbolValue.InSegment)
                        expressions[key] = _namespaceEquExpressions[key];
                    if (equValue is null) continue;

                    publicSymbols.Add(new PublicSymbol(decl.Name, equValue));
                }
                else if (_labelSegmentPositions.TryGetValue(key, out var segPos))
                {
                    publicSymbols.Add(new PublicSymbol(decl.Name, new SymbolValue.InSegment(segPos)));
                }
                else if (_state.SymbolTable.TryResolve(key, out var val))
                {
                    if (_fixedFormulas.TryGetValue(key, out var formula)) expressions[key] = formula();
                    publicSymbols.Add(new PublicSymbol(decl.Name, new SymbolValue.Absolute(val)));
                }
            }

            var externRefs = new List<ExternalReference>();
            foreach (var decl in _state.ModuleLinkage.GetExternDeclarations())
            {
                var sites = _externUseSites.TryGetValue(decl.Name, out var list)
                    ? (IEnumerable<SegmentPosition>)list
                    : Array.Empty<SegmentPosition>();
                externRefs.Add(new ExternalReference(decl.Name, sites));
            }

            var sourceMapEntries = new List<SourceMapEntry>(_sourceMap.Count);
            foreach (var pair in _sourceMap)
            {
                sourceMapEntries.Add(new SourceMapEntry(pair.Key, pair.Value));
            }

            var metadata = new SourceObjectMetadata(
                cpuId: _request.Configuration.CpuId,
                dialectId: _request.Configuration.DialectId,
                dialectVersion: "1.0",
                generatorVersion: "1.0.0",
                credits: _request.Configuration.Credits);

            return new SourceObject(metadata, segments, publicSymbols, externRefs, _fixups, sourceMapEntries,
                _sourceMode ?? _request.Configuration.Mode, expressions,
                _numericUses.Select(format => format()).Where(text => text.Contains('-')
                    && text.Contains(RelocatableLocationMarkerPrefix, StringComparison.Ordinal)));
        }

        private bool IsEquOrAsetLine(LineNode line)
        {
            if (line.Statements.Count == 0)
            {
                return false;
            }

            var opts = new PseudoInstructionParserOptions(
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ColonAsDataSeparator),
                _request.Configuration.StringLiteralEncodingCodePage);
            return _engine._pseudoInstructionParser.TryParse(line.Statements[0], line.Location.SourceName, line.Location.Line, opts, out var res)
                && res is not null
                && res.Node.Kind is PseudoInstructionKind.Equ or PseudoInstructionKind.Aset;
        }

        private AssemblyMode? _sourceMode;

        // Preserve provenance for fixed ORG expressions without changing their emitted bytes.
        // Bind now, then expand after all forward labels have acquired segment positions.
        private readonly Dictionary<string, Func<string>> _fixedFormulas = new(StringComparer.Ordinal);
        private readonly List<Func<string>> _numericUses = new();
        private readonly Dictionary<SegmentPosition, string> _fixedMarkers = new();

        private void CaptureFixedExpression(ExpressionNode node, SourceLocation loc, string? definition)
        {
            if (_resolver.BoundNames.Count == 0 && !ContainsCurrentLocation(node)) return;
            var names = new Dictionary<string, string>(_resolver.BoundNames, StringComparer.Ordinal);
            var current = ContainsCurrentLocation(node) ? CurrentLocationFixupText(true) : string.Empty;
            string Format() => Render(node, loc, name =>
            {
                var key = names.GetValueOrDefault(name, name);
                if (_labelSegmentPositions.TryGetValue(key, out var position))
                {
                    if (!_fixedMarkers.TryGetValue(position, out var marker))
                        _fixedMarkers[position] = marker = RelocatableLocationFixupText(position);
                    return marker;
                }
                if (_fixedFormulas.TryGetValue(key, out var formula))
                {
                    var expanded = formula();
                    if (expanded.Contains(RelocatableLocationMarkerPrefix, StringComparison.Ordinal))
                        return expanded;
                }
                return _resolver.TryResolveKnownValue(key, out var value)
                    ? ToSignedValue(value).ToString(CultureInfo.InvariantCulture) : key;
            }, () => current);

            if (definition is null) _numericUses.Add(Format);
            else
            {
                string? cached = null;
                _fixedFormulas[definition] = () =>
                {
                    if (cached is not null) return cached;
                    cached = "0"; // Break recursive definitions already diagnosed by the symbol table.
                    return cached = Format();
                };
            }
        }

        private int ExecuteStatement(LineNode line, int statementIndex, LineProvenance provenance, List<byte> lineBytes)
        {
            var stmt = line.Statements[statementIndex];
            var stmtLoc = new SourceLocation(line.Location.SourceName, line.Location.Line, stmt.Column);

            // A file-wide setting, independent of the twelve positional $SW switches.
            if (stmt.Text.Equals("$MODERN", StringComparison.OrdinalIgnoreCase)
                || stmt.Text.Equals("$TRADITIONAL", StringComparison.OrdinalIgnoreCase))
            {
                var mode = stmt.Text.Equals("$MODERN", StringComparison.OrdinalIgnoreCase)
                    ? AssemblyMode.Modern : AssemblyMode.Traditional;
                if (_sourceMode.HasValue && _sourceMode != mode)
                    _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, stmtLoc,
                        "$MODERN and $TRADITIONAL cannot be combined."), provenance);
                _sourceMode = mode;
                return 1;
            }

            // 1. Dollar commands
            if (_engine._dollarCommandParser.TryParse(stmt, line.Location.SourceName, line.Location.Line, out var cmdResult)
                && cmdResult is not null)
            {
                if (_isPureStandard)
                {
                    _bridge.ReportDiagnostic(
                        new Diagnostic(
                            SyntaxErrorCode,
                            stmtLoc,
                            string.Concat("Syntax error: OHM $-command '", cmdResult.Node.HeadSpelling, "' is not supported in pure Z80 mode.")),
                        provenance);
                    return 1;
                }

                foreach (var d in cmdResult.Diagnostics)
                {
                    _bridge.ReportDiagnostic(d, provenance);
                    if (_bridge.AbortedByBatchStop) return 1;
                }

                HandleDollarCommand(cmdResult.Node, stmtLoc, provenance);
                return 1;
            }

            // 2. Scope directives (PUBLIC / EXTRN)
            if (_engine._scopeDirectiveParser.TryParse(stmt, line.Location.SourceName, line.Location.Line, out var scopeResult)
                && scopeResult is not null)
            {
                foreach (var d in scopeResult.Diagnostics)
                {
                    _bridge.ReportDiagnostic(d, provenance);
                    if (_bridge.AbortedByBatchStop) return 1;
                }

                foreach (var name in scopeResult.Node.Names)
                {
                    if (scopeResult.Node.Kind == ScopeDirectiveKind.Public)
                    {
                        _state.ModuleLinkage.DeclarePublic(name, stmtLoc);
                    }
                    else
                    {
                        _state.ModuleLinkage.DeclareExtern(name, stmtLoc);
                    }
                }

                return 1;
            }

            // 3. Common pseudo-instructions (ORG / OFFSET / DB / DM / DW / DS / EQU / ASET / END)
            var pseudoOpts = new PseudoInstructionParserOptions(
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ColonAsDataSeparator),
                _request.Configuration.StringLiteralEncodingCodePage);
            if (_engine._pseudoInstructionParser.TryParse(stmt, line.Location.SourceName, line.Location.Line, pseudoOpts, out var pseudoResult)
                && pseudoResult is not null)
            {
                foreach (var d in pseudoResult.Diagnostics)
                {
                    _bridge.ReportDiagnostic(d, provenance);
                    if (_bridge.AbortedByBatchStop) return 1;
                }

                HandlePseudoInstruction(line, pseudoResult.Node, stmtLoc, provenance, lineBytes);
                return 1;
            }

            // 4. Structured control statements (with Y/% switch propagation and inline closer handling)
            var exprOpts = new ExpressionParserOptions(
                multiplicativePrecedence: _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.MultiplicativePrecedence),
                allowPercentLeadingSymbols: _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols));
            if (_engine._structuredStatementParser.TryParse(line, statementIndex, exprOpts, out var structResult)
                && structResult is not null)
            {
                if (_isPureStandard)
                {
                    _bridge.ReportDiagnostic(
                        new Diagnostic(
                            SyntaxErrorCode,
                            stmtLoc,
                            string.Concat("Syntax error: OHM structured control statement '", structResult.Node.HeadSpelling, "' is not supported in pure Z80 mode.")),
                        provenance);
                    return 1;
                }

                return HandleStructuredStatement(line, statementIndex, structResult.Node, stmtLoc, provenance, lineBytes);
            }

            // 4b. Inline embedded closer in a normal statement (e.g. `SBC HL,DE ] UNTIL C` from `[ INC A:SBC HL,DE ] UNTIL C`)
            if (TrySplitEmbeddedCloser(stmt.Text, out var leadingStmtText, out var trailingCloserText))
            {
                if (_isPureStandard)
                {
                    _bridge.ReportDiagnostic(
                        new Diagnostic(
                            SyntaxErrorCode,
                            stmtLoc,
                            "Syntax error: OHM structured block delimiter is not supported in pure Z80 mode."),
                        provenance);
                    return 1;
                }

                if (leadingStmtText.Length > 0)
                {
                    ExecuteInlineSubStatement(leadingStmtText, stmt.Column, line.Location, provenance, lineBytes);
                }

                if (!_bridge.AbortedByBatchStop)
                {
                    ExecuteInlineSubStatement(trailingCloserText, stmt.Column, line.Location, provenance, lineBytes);
                }

                return 1;
            }

            // 5. CPU instruction via pack-driven parser + encoder (with headless CALL and CALL+RET -> JP in OHM mode only)
            if (_isPureStandard)
            {
                HandleCpuInstruction(stmt, stmtLoc, provenance, lineBytes);
                return 1;
            }

            return HandleCpuInstructionWithCallRules(line, statementIndex, stmtLoc, provenance, lineBytes);
        }

        private void HandleDollarCommand(DollarCommandNode node, SourceLocation loc, LineProvenance provenance)
        {
            switch (node.Kind)
            {
                case DollarCommandKind.Sw:
                    if (!_bridge.TryApplySourceSwitches(node.OperandText))
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, loc, string.Concat("Syntax error: invalid $SW operand '", node.OperandText, "'.")), provenance);
                    }
                    break;

                case DollarCommandKind.Begin:
                    foreach (var d in _state.ModuleTracker.OpenModule(node.OperandText, loc))
                    {
                        _bridge.ReportDiagnostic(d, provenance);
                    }
                    break;

                case DollarCommandKind.End:
                    foreach (var d in _state.ModuleTracker.CloseModule(loc))
                    {
                        _bridge.ReportDiagnostic(d, provenance);
                    }
                    break;

                case DollarCommandKind.List:
                    if (string.Equals(node.OperandText.Trim(), "OFF", StringComparison.OrdinalIgnoreCase))
                    {
                        _listingEnabled = false;
                    }
                    else if (string.Equals(node.OperandText.Trim(), "ON", StringComparison.OrdinalIgnoreCase)
                        || string.IsNullOrWhiteSpace(node.OperandText))
                    {
                        _listingEnabled = true;
                    }
                    break;

                case DollarCommandKind.Deferred:
                    if (string.Equals(node.HeadSpelling, "$HITKEY", StringComparison.OrdinalIgnoreCase))
                    {
                        _bridge.RequestHitKey(
                            string.IsNullOrWhiteSpace(node.OperandText) ? null : node.OperandText,
                            loc);
                    }
                    else if (string.Equals(node.HeadSpelling, "$JMP", StringComparison.OrdinalIgnoreCase))
                    {
                        _branchPolicy = CpuBranchPolicy.Automatic;
                    }
                    else if (string.Equals(node.HeadSpelling, "$JR", StringComparison.OrdinalIgnoreCase))
                    {
                        _branchPolicy = CpuBranchPolicy.Relative;
                    }
                    else if (string.Equals(node.HeadSpelling, "$JP", StringComparison.OrdinalIgnoreCase))
                    {
                        _branchPolicy = CpuBranchPolicy.Absolute;
                    }
                    break;

                case DollarCommandKind.Unknown:
                    _bridge.ReportDiagnostic(
                        new Diagnostic(SyntaxErrorCode, loc, string.Concat("Syntax error: unknown command '", node.HeadSpelling, "'.")),
                        provenance);
                    break;
            }
        }

        private void HandlePseudoInstruction(
            LineNode line,
            PseudoInstructionNode node,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            switch (node.Kind)
            {
                case PseudoInstructionKind.Namespace:
                    if (!ValidNamespace(node))
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, loc,
                            "NAMESPACE requires one unqualified name."), provenance);
                        return;
                    }

                    _namespace = node.Operands[0].Text;
                    _locationCounter = 0;
                    _hasOrg = true;
                    StartSegment(SegmentPlacement.ForNamespace(_namespace));
                    break;

                case PseudoInstructionKind.Org:
                    if (node.Operands.Count == 1
                        && TryEvaluateExpression(node.Operands[0].Text, loc, provenance, out var orgVal, out _, out _, out _, requireNumber: true))
                    {
                        if (orgVal > ushort.MaxValue)
                        {
                            _bridge.ReportDiagnostic(new Diagnostic(OutOfRangeCode, loc, "Out of renge: ORG address exceeds 16-bit range."), provenance);
                            return;
                        }

                        _locationCounter = orgVal;
                        _hasOrg = true;
                        StartSegment(SegmentPlacement.AtAddress(new Address((ushort)orgVal)));
                    }
                    else
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(IllegalExpressionCode, loc, "Illegal expression: ORG requires a numeric address."), provenance);
                    }
                    break;

                case PseudoInstructionKind.Offset:
                    if (node.Operands.Count == 1
                        && TryEvaluateExpression(node.Operands[0].Text, loc, provenance, out var offsetVal, out _, out _, out _, requireNumber: true))
                    {
                        _offsetBias = offsetVal;
                    }
                    break;

                case PseudoInstructionKind.Equ:
                case PseudoInstructionKind.Aset:
                    if (!line.HasSymbol)
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, loc, "Syntax error: EQU/ASET requires a symbol name."), provenance);
                        return;
                    }

                    var kind = node.Kind == PseudoInstructionKind.Equ ? SymbolDefinitionKind.Equ : SymbolDefinitionKind.Aset;
                    var symbolKey = DefinitionKey(line.Symbol!, _namespace, _state.ModuleTracker, provenance);
                    var aliasKey = kind == SymbolDefinitionKind.Equ && _namespaceEquExpressions.ContainsKey(symbolKey)
                        ? symbolKey : null;
                    if (node.Operands.Count == 1
                        && TryEvaluateExpression(node.Operands[0].Text, loc, provenance, out var symVal, out var equIsExtern,
                            out var equExpression, out _, requireNumber: aliasKey is null, aliasKey: aliasKey, definition: symbolKey))
                    {
                        var isNamespaceRelocationEqu = aliasKey is not null && _lastExpressionHasNamespaceRelocation;
                        DefineSymbol(line.Symbol!, kind, isNamespaceRelocationEqu ? 0 : symVal, line.Location, provenance);
                        if (kind == SymbolDefinitionKind.Equ && _namespaceEquNames.Contains(symbolKey)
                            && equExpression is not null && _resolver.UnresolvedExternSymbols.Count > 0)
                        {
                            _state.ExternalEqus[symbolKey] = (equExpression, _resolver.UnresolvedExternSymbols.ToArray());
                        }
                        if (isNamespaceRelocationEqu
                            && equIsExtern
                            && equExpression is not null)
                        {
                            _namespaceEquExpressions[symbolKey] = equExpression;
                        }
                    }
                    break;

                case PseudoInstructionKind.Db:
                case PseudoInstructionKind.Dm:
                    if (!EnsureOrg(loc, provenance)) return;
                    foreach (var op in node.Operands)
                    {
                        if (op.Kind == PseudoInstructionOperandKind.StringLiteral)
                        {
                            if (TryEncodeStringBytes(op.LiteralValue!, loc, provenance, out var encoded))
                            {
                                EmitBytes(encoded, loc, lineBytes);
                            }
                        }
                        else
                        {
                            if (TryEvaluateExpression(op.Text, loc, provenance, out var byteVal, out var isExtern, out var externExpr))
                            {
                                if (isExtern && _request.PassNumber == 2)
                                {
                                    RecordFixup(FixupWidth.Bits8, FixupKind.Absolute, externExpr!, _resolver.UnresolvedExternSymbols);
                                }

                                EmitBytes([(byte)(byteVal & 0xFF)], loc, lineBytes);
                            }
                            else if (_request.PassNumber == 1)
                            {
                                EmitBytes([0], loc, lineBytes);
                            }
                        }
                    }
                    break;

                case PseudoInstructionKind.Dw:
                    if (!EnsureOrg(loc, provenance)) return;
                    foreach (var op in node.Operands)
                    {
                        if (TryEvaluateExpression(op.Text, loc, provenance, out var wordVal, out var isExtern, out var externExpr))
                        {
                            if (isExtern && _request.PassNumber == 2)
                            {
                                RecordFixup(FixupWidth.Bits16, FixupKind.Absolute, externExpr!, _resolver.UnresolvedExternSymbols);
                            }

                            EmitBytes([(byte)(wordVal & 0xFF), (byte)((wordVal >> 8) & 0xFF)], loc, lineBytes);
                        }
                        else if (_request.PassNumber == 1)
                        {
                            EmitBytes([0, 0], loc, lineBytes);
                        }
                    }
                    break;

                case PseudoInstructionKind.Ds:
                    if (!EnsureOrg(loc, provenance)) return;
                    if (node.Operands.Count >= 1
                        && TryEvaluateExpression(node.Operands[0].Text, loc, provenance, out var countVal, out _, out _, out _, requireNumber: true))
                    {
                        if (countVal > Segment.MaximumAddressSpaceSize)
                        {
                            _bridge.ReportDiagnostic(new Diagnostic(OutOfRangeCode, loc, "Out of renge: DS size exceeds address space."), provenance);
                            return;
                        }

                        var fill = new byte[(int)countVal];
                        EmitBytes(fill, loc, lineBytes);
                    }
                    break;

                case PseudoInstructionKind.End:
                    _ended = true;
                    break;
            }
        }

        private int HandleCpuInstructionWithCallRules(
            LineNode line,
            int statementIndex,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes)
        {
            var stmt = line.Statements[statementIndex];
            var text = stmt.Text.Trim(' ', '\t');
            var allowLower = _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowLowerCaseMnemonics);

            // 1. Check same-statement trailing RET:
            //    - `CALL cc,target RET` -> do NOT replace with JP; execute `CALL cc,target` then `RET`.
            //    - `CALL target RET`    -> replace with `JP target` (when pack defines JP).
            //    - `target RET`         -> replace with `JP target` when target is a valid headless CALL target.
            if (TrySplitTrailingRet(text, allowLower, out var beforeRet))
            {
                if (TryParseCallForm(beforeRet, allowLower, out var callCond, out var callTarget))
                {
                    if (callCond is not null)
                    {
                        // Conditional CALL + RET is explicitly NOT replaced with JP.
                        HandleCpuInstruction(StatementNode.FromText(beforeRet, stmt.Column), loc, provenance, lineBytes);
                        if (!_bridge.AbortedByBatchStop)
                        {
                            HandleCpuInstruction(StatementNode.FromText("RET", stmt.Column), loc, provenance, lineBytes);
                        }

                        return 1;
                    }

                    if (PackHasMnemonic("JP"))
                    {
                        HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", callTarget), stmt.Column), loc, provenance, lineBytes);
                        return 1;
                    }
                }
                else if (IsSingleToken(beforeRet)
                    && !IsKnownPackMnemonic(beforeRet, allowLower)
                    && IsHeadlessCallTarget(beforeRet)
                    && PackHasMnemonic("JP"))
                {
                    HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", beforeRet), stmt.Column), loc, provenance, lineBytes);
                    return 1;
                }
            }

            // 2. Check next statement on the same line being bare `RET` (multi-statement colon form):
            //    - `CALL target : RET` -> `JP target` (consumes both statements).
            //    - `target : RET`      -> `JP target` (consumes both statements).
            //    - `CALL cc,target : RET` -> NOT replaced (falls through to normal execution).
            if (statementIndex + 1 < line.Statements.Count
                && IsBareRet(line.Statements[statementIndex + 1].Text, allowLower)
                && PackHasMnemonic("JP"))
            {
                if (TryParseCallForm(text, allowLower, out var callCond, out var callTarget))
                {
                    if (callCond is null)
                    {
                        HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", callTarget), stmt.Column), loc, provenance, lineBytes);
                        return 2;
                    }
                }
                else if (IsSingleToken(text)
                    && !IsKnownPackMnemonic(text, allowLower)
                    && IsHeadlessCallTarget(text))
                {
                    HandleCpuInstruction(StatementNode.FromText(string.Concat("JP ", text), stmt.Column), loc, provenance, lineBytes);
                    return 2;
                }
            }

            // 3. Bare headless CALL: single token that is not a known pack mnemonic,
            //    and is a valid headless CALL target (non-$-prefixed numeric literal or known symbol).
            if (IsSingleToken(text)
                && !IsKnownPackMnemonic(text, allowLower)
                && IsHeadlessCallTarget(text)
                && PackHasMnemonic("CALL"))
            {
                HandleCpuInstruction(StatementNode.FromText(string.Concat("CALL ", text), stmt.Column), loc, provenance, lineBytes);
                return 1;
            }

            HandleCpuInstruction(stmt, loc, provenance, lineBytes);
            return 1;
        }

        private bool TryExecuteConditionalCallOrJp(
            LineNode line,
            int statementIndex,
            StructuredStatementNode node,
            SourceLocation loc,
            LineProvenance provenance,
            List<byte> lineBytes,
            out int consumedStatements)
        {
            consumedStatements = 1;
            if (node.Condition is null || node.Condition.Kind != ExpressionNodeKind.SymbolReference)
            {
                return false;
            }

            var allowLower = _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowLowerCaseMnemonics);
            var condName = node.Condition.Name!;
            if (!TryFindConditionCode(condName, out _))
            {
                return false;
            }

            if (!PackHasMnemonic("JP"))
            {
                return false;
            }

            var stmt = line.Statements[statementIndex];
            var operand = node.OperandText.Trim(' ', '\t');

            // Case A: inline body in the same statement, e.g. `IF Z LABEL RET`, `IF Z CALL LABEL RET`, `IF Z JP LABEL`.
            if (operand.Length > condName.Length && operand.StartsWith(condName, StringComparison.Ordinal))
            {
                var inlineBody = operand.Substring(condName.Length).Trim(' ', '\t');
                if (inlineBody.Length > 0 && TryResolveTailJumpTarget(inlineBody, allowLower, out var inlineTarget))
                {
                    HandleCpuInstruction(
                        StatementNode.FromText(string.Concat("JP ", condName, ",", inlineTarget), stmt.Column),
                        loc,
                        provenance,
                        lineBytes);
                    return true;
                }
            }

            // Case B: colon-separated same-line body, e.g. `IF Z : LABEL : RET`, `IF Z : LABEL RET`, `IF Z : JP LABEL`.
            if (statementIndex + 1 < line.Statements.Count)
            {
                var nextText = line.Statements[statementIndex + 1].Text.Trim(' ', '\t');
                if (TryResolveTailJumpTarget(nextText, allowLower, out var nextTarget))
                {
                    HandleCpuInstruction(
                        StatementNode.FromText(string.Concat("JP ", condName, ",", nextTarget), stmt.Column),
                        loc,
                        provenance,
                        lineBytes);
                    consumedStatements = 2;
                    return true;
                }

                if (statementIndex + 2 < line.Statements.Count
                    && IsBareRet(line.Statements[statementIndex + 2].Text, allowLower))
                {
                    if (TryParseCallForm(nextText, allowLower, out var callCond, out var callTarget) && callCond is null)
                    {
                        HandleCpuInstruction(
                            StatementNode.FromText(string.Concat("JP ", condName, ",", callTarget), stmt.Column),
                            loc,
                            provenance,
                            lineBytes);
                        consumedStatements = 3;
                        return true;
                    }

                    if (IsSingleToken(nextText)
                        && !IsKnownPackMnemonic(nextText, allowLower)
                        && IsHeadlessCallTarget(nextText))
                    {
                        HandleCpuInstruction(
                            StatementNode.FromText(string.Concat("JP ", condName, ",", nextText), stmt.Column),
                            loc,
                            provenance,
                            lineBytes);
                        consumedStatements = 3;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryResolveTailJumpTarget(string bodyText, bool allowLower, out string target)
        {
            target = string.Empty;

            // `JP target` (unconditional)
            if (TrySplitHeadAndRest(bodyText, out var head, out var rest)
                && MatchMnemonicName(head, "JP", allowLower)
                && rest.Length > 0
                && !rest.Contains(','))
            {
                target = rest;
                return true;
            }

            // `CALL target RET` or `target RET`
            if (TrySplitTrailingRet(bodyText, allowLower, out var beforeRet))
            {
                if (TryParseCallForm(beforeRet, allowLower, out var callCond, out var callTarget))
                {
                    if (callCond is null)
                    {
                        target = callTarget;
                        return true;
                    }

                    return false;
                }

                if (IsSingleToken(beforeRet)
                    && !IsKnownPackMnemonic(beforeRet, allowLower)
                    && IsHeadlessCallTarget(beforeRet))
                {
                    target = beforeRet;
                    return true;
                }
            }

            return false;
        }

        private void CollectKnownSymbols(IReadOnlyList<ExpandedLineNode> lines)
        {
            _knownSymbols.Clear();
            var modules = new ModuleTracker();
            string? group = null;
            var segment = 0;
            var currentSegmentRelocatable = false;
            var options = new PseudoInstructionParserOptions(
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ColonAsDataSeparator),
                _request.Configuration.StringLiteralEncodingCodePage);
            foreach (var expanded in lines)
            {
                var line = expanded.Line;
                if (line.HasSymbol)
                {
                    IndexDefinition(expanded, group, modules, segment, currentSegmentRelocatable);
                }

                foreach (var stmt in line.Statements)
                {
                    if (_engine._pseudoInstructionParser.TryParse(stmt, line.Location.SourceName, line.Location.Line, options, out var pseudo)
                        && pseudo is not null)
                    {
                        if (pseudo.Node.Kind == PseudoInstructionKind.End) return;
                        if (pseudo.Node.Kind == PseudoInstructionKind.Namespace && ValidNamespace(pseudo.Node))
                        {
                            group = pseudo.Node.Operands[0].Text;
                            segment++;
                            currentSegmentRelocatable = true;
                        }
                        else if (pseudo.Node.Kind == PseudoInstructionKind.Org)
                        {
                            segment++;
                            currentSegmentRelocatable = false;
                        }
                    }

                    if (_engine._dollarCommandParser.TryParse(stmt, line.Location.SourceName, line.Location.Line, out var command)
                        && command is not null)
                    {
                        if (command.Node.Kind == DollarCommandKind.Begin)
                            modules.OpenModule(command.Node.OperandText, line.Location);
                        if (command.Node.Kind == DollarCommandKind.End)
                            modules.CloseModule(line.Location);
                    }

                    if (_engine._scopeDirectiveParser.TryParse(stmt, line.Location.SourceName, line.Location.Line, out var scope)
                        && scope is not null
                        && scope.Node.Kind == ScopeDirectiveKind.Extern)
                    {
                        foreach (var name in scope.Node.Names)
                        {
                            _knownSymbols.Add(name);
                        }
                    }
                }
            }
        }

        private bool IsHeadlessCallTarget(string token)
        {
            if (token.Length == 0)
            {
                return false;
            }

            // Manual rule (■CALL命令): $-prefixed numeric literals cannot omit CALL.
            if (token[0] == '$')
            {
                return false;
            }

            // Non-goal (OHM-0046): bare '[' and ']' are block delimiters, not headless CALL targets.
            if (token == "[" || token == "]")
            {
                return false;
            }

            // Known symbol defined or declared EXTRN in this pass (or already in pass 1 symbol table).
            if (_knownSymbols.Contains(token)
                || (_pass1State is not null && _pass1State.SymbolTable.TryResolve(token, out _)))
            {
                return true;
            }

            // Non-$-prefixed numeric literal (decimal, H-suffixed hex, 0x hex, B-suffixed binary, or %-prefixed binary when % switch is OFF).
            if (IsNonDollarNumericLiteral(token, _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols)))
            {
                return true;
            }

            return false;
        }

        private static bool IsNonDollarNumericLiteral(string token, bool allowPercentLeadingSymbols)
        {
            if (token.Length == 0)
            {
                return false;
            }

            if (token[0] == '%')
            {
                if (allowPercentLeadingSymbols || token.Length < 2)
                {
                    return false;
                }

                for (var i = 1; i < token.Length; i++)
                {
                    if (token[i] != '0' && token[i] != '1')
                    {
                        return false;
                    }
                }

                return true;
            }

            if (token[0] < '0' || token[0] > '9')
            {
                return false;
            }

            if (token.Length > 2 && token[0] == '0' && (token[1] == 'x' || token[1] == 'X'))
            {
                return uint.TryParse(token.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);
            }

            var last = token[^1];
            if (last == 'H' || last == 'h')
            {
                return token.Length > 1
                    && uint.TryParse(token.AsSpan(0, token.Length - 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);
            }

            if (last == 'B' || last == 'b')
            {
                if (token.Length < 2)
                {
                    return false;
                }

                for (var i = 0; i < token.Length - 1; i++)
                {
                    if (token[i] != '0' && token[i] != '1')
                    {
                        return false;
                    }
                }

                return true;
            }

            return uint.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out _);
        }

        private bool IsKnownPackMnemonic(string token, bool allowLower)
        {
            for (var i = 0; i < _pack.Instructions.Count; i++)
            {
                var def = _pack.Instructions[i];
                if (def is not null && MatchMnemonicName(token, def.Mnemonic, allowLower))
                {
                    return true;
                }
            }

            for (var i = 0; i < _pack.DialectMappings.Count; i++)
            {
                var map = _pack.DialectMappings[i];
                if (map is not null && MatchMnemonicName(token, map.Spelling, allowLower))
                {
                    return true;
                }
            }

            return false;
        }

        private bool PackHasMnemonic(string canonical)
        {
            for (var i = 0; i < _pack.Instructions.Count; i++)
            {
                var def = _pack.Instructions[i];
                if (def is not null && AsciiMnemonic.Equals(def.Mnemonic, canonical))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchMnemonicName(string candidate, string expected, bool allowLower) =>
            allowLower ? AsciiMnemonic.Equals(candidate, expected) : AsciiMnemonic.EqualsExact(candidate, expected);

        private static bool IsSingleToken(string text)
        {
            if (text.Length == 0)
            {
                return false;
            }

            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ' || text[i] == '\t')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsBareRet(string text, bool allowLower)
        {
            var trimmed = text.Trim(' ', '\t');
            return MatchMnemonicName(trimmed, "RET", allowLower);
        }

        private static bool TrySplitHeadAndRest(string text, out string head, out string rest)
        {
            head = string.Empty;
            rest = string.Empty;
            var pos = 0;
            while (pos < text.Length && text[pos] != ' ' && text[pos] != '\t')
            {
                pos++;
            }

            if (pos == 0 || pos >= text.Length)
            {
                return false;
            }

            head = text.Substring(0, pos);
            rest = text.Substring(pos).Trim(' ', '\t');
            return rest.Length > 0;
        }

        private static bool TrySplitTrailingRet(string text, bool allowLower, out string beforeRet)
        {
            beforeRet = string.Empty;
            var end = text.Length;
            while (end > 0 && (text[end - 1] == ' ' || text[end - 1] == '\t'))
            {
                end--;
            }

            var tokenStart = end;
            while (tokenStart > 0 && text[tokenStart - 1] != ' ' && text[tokenStart - 1] != '\t')
            {
                tokenStart--;
            }

            if (tokenStart == 0 || tokenStart == end)
            {
                return false;
            }

            var trailing = text.Substring(tokenStart, end - tokenStart);
            if (!MatchMnemonicName(trailing, "RET", allowLower))
            {
                return false;
            }

            var prefix = text.Substring(0, tokenStart).TrimEnd(' ', '\t');
            if (prefix.Length == 0)
            {
                return false;
            }

            beforeRet = prefix;
            return true;
        }

        private static bool TryParseCallForm(string text, bool allowLower, out string? condition, out string target)
        {
            condition = null;
            target = string.Empty;
            if (!TrySplitHeadAndRest(text, out var head, out var rest)
                || !MatchMnemonicName(head, "CALL", allowLower))
            {
                return false;
            }

            var comma = rest.IndexOf(',');
            if (comma >= 0)
            {
                condition = rest.Substring(0, comma).Trim(' ', '\t');
                target = rest.Substring(comma + 1).Trim(' ', '\t');
                return condition.Length > 0 && target.Length > 0;
            }

            target = rest;
            return target.Length > 0;
        }

        private void HandleCpuInstruction(StatementNode stmt, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            var parseOpts = new PackStatementParserOptions(
                allowLowerCaseMnemonics: _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowLowerCaseMnemonics),
                allowExtendedSyntax: !_isPureStandard);
            var parsed = _engine._packStatementParser.ParseStatement(stmt.Text, _pack, _cpuState, parseOpts);

            foreach (var d in parsed.Diagnostics)
            {
                var localized = d.Location.HasValue ? d : new Diagnostic(d.Code, loc, d.Message);
                _bridge.ReportDiagnostic(localized, provenance);
                if (_bridge.AbortedByBatchStop) return;
            }

            if (!parsed.Success || parsed.Node is null)
            {
                return;
            }

            if (!EnsureOrg(loc, provenance))
            {
                return;
            }

            for (var nodeIndex = 0; nodeIndex < parsed.Nodes.Count; nodeIndex++)
            {
                ExecuteInstructionNode(parsed.Nodes[nodeIndex], loc, provenance, lineBytes);
                if (_bridge.AbortedByBatchStop)
                {
                    return;
                }
            }
        }

        private void ExecuteInstructionNode(CpuInstructionNode instr, SourceLocation loc, LineProvenance provenance, List<byte> lineBytes)
        {
            _pack.TryFindInstruction(instr.Reference, out var definition);
            BranchRangeRule? branchRule = null;
            if (definition is not null)
            {
                TryFindBranchRule(definition.Mnemonic, out branchRule);
            }

            var resolvedList = new List<CpuResolvedOperand>(instr.Operands.Count);
            var pendingFixups = new List<(string Expr, List<string> Externs, bool IsRelative, int WidthBits)>();
            var relativeOperandIndex = -1;
            var relativeTargetAddress = 0u;
            var relativeTargetResolved = false;
            var relativeIsExtern = false;

            for (var i = 0; i < instr.Operands.Count; i++)
            {
                var op = instr.Operands[i];
                var pattern = definition is not null && i < definition.Operands.Count ? definition.Operands[i] : null;
                AddressingModeDefinition? mode = null;
                if (pattern is not null)
                {
                    _pack.TryFindAddressingMode(pattern.ModeName, out mode);
                }

                if (mode is not null && mode.Notation == OperandNotationKind.IndirectRegister)
                {
                    if (TryExtractIndirectRegisterName(op.Text, out var innerRegName)
                        && _pack.TryFindRegister(innerRegName, out var innerReg)
                        && innerReg is not null)
                    {
                        resolvedList.Add(CpuResolvedOperand.RegisterCode((uint)innerReg.Code));
                    }
                    else
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(IllegalRegisterCode, loc, string.Concat("Illegal register: '", op.Text, "'.")), provenance);
                        return;
                    }

                    continue;
                }

                if (mode is not null && mode.Notation == OperandNotationKind.IndirectIndexed)
                {
                    if (!TryExtractIndexedDisplacementExpression(op.Text, out var dispExpr))
                    {
                        _bridge.ReportDiagnostic(new Diagnostic(IllegalExpressionCode, loc, string.Concat("Illegal expression: '", op.Text, "'.")), provenance);
                        return;
                    }

                    if (TryEvaluateExpression(dispExpr, loc, provenance, out var dispVal, out var dispExtern, out var dispExternExpr))
                    {
                        if (dispExtern && _request.PassNumber == 2)
                        {
                            pendingFixups.Add((dispExternExpr!, new List<string>(_resolver.UnresolvedExternSymbols), false, 8));
                            resolvedList.Add(CpuResolvedOperand.Integer(0, null));
                        }
                        else
                        {
                            var signedDisp = unchecked((int)dispVal);
                            if (_request.PassNumber == 2 && (signedDisp < -128 || signedDisp > 127))
                            {
                                _bridge.ReportDiagnostic(
                                    new Diagnostic(
                                        OutOfRangeCode,
                                        loc,
                                        string.Concat("Out of renge: indexed displacement ", signedDisp.ToString(CultureInfo.InvariantCulture), " exceeds -128..127.")),
                                    provenance);
                                return;
                            }

                            resolvedList.Add(CpuResolvedOperand.Integer((uint)(signedDisp & 0xFF), null));
                        }
                    }
                    else
                    {
                        resolvedList.Add(CpuResolvedOperand.Integer(0, null));
                    }

                    continue;
                }

                var isRelativeTarget = branchRule is not null
                    && pattern is not null
                    && pattern.WidthBits < _pack.AddressModel.AddressWidthBits
                    && mode is not null
                    && mode.Notation == OperandNotationKind.Immediate
                    && (pattern.ValueKind == CpuOperandValueKind.Address || pattern.ValueKind == CpuOperandValueKind.Integer);

                switch (op.Kind)
                {
                    case CpuOperandKind.Register:
                        if (_pack.TryFindRegister(op.Text!, out var reg) && reg is not null)
                        {
                            resolvedList.Add(CpuResolvedOperand.RegisterCode((uint)reg.Code));
                        }
                        else
                        {
                            _bridge.ReportDiagnostic(new Diagnostic(IllegalRegisterCode, loc, string.Concat("Illegal register: '", op.Text, "'.")), provenance);
                            return;
                        }
                        break;

                    case CpuOperandKind.Condition:
                        if (TryFindConditionCode(op.Text!, out var ccCode))
                        {
                            resolvedList.Add(CpuResolvedOperand.ConditionCode(ccCode));
                        }
                        else
                        {
                            _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, loc, string.Concat("Syntax error: unknown condition '", op.Text, "'.")), provenance);
                            return;
                        }
                        break;

                    case CpuOperandKind.Literal:
                        if (isRelativeTarget)
                        {
                            relativeOperandIndex = i;
                            relativeTargetAddress = op.Literal!.Value;
                            relativeTargetResolved = true;
                            relativeIsExtern = IsCurrentSegmentRelocatable;
                            if (relativeIsExtern && _request.PassNumber == 2)
                            {
                                pendingFixups.Add((
                                    op.Literal.Value.ToString(CultureInfo.InvariantCulture),
                                    new List<string>(),
                                    true,
                                    pattern!.WidthBits));
                            }

                            resolvedList.Add(CpuResolvedOperand.Integer(0, null));
                        }
                        else
                        {
                            resolvedList.Add(CpuResolvedOperand.Integer(
                                op.Literal!.Value,
                                op.Literal.IsSourceLiteral ? op.Literal : null));
                        }
                        break;

                    case CpuOperandKind.Symbol:
                    case CpuOperandKind.ExpressionText:
                        if (TryEvaluateExpression(op.Text!, loc, provenance, out var exprVal, out var isExtern, out var externExpr, out var literalNotation))
                        {
                            if (isRelativeTarget)
                            {
                                relativeOperandIndex = i;
                                relativeIsExtern = isExtern || IsCurrentSegmentRelocatable;
                                relativeTargetAddress = exprVal;
                                relativeTargetResolved = !isExtern;
                                if (relativeIsExtern && _request.PassNumber == 2)
                                {
                                    pendingFixups.Add((
                                        isExtern ? externExpr! : exprVal.ToString(CultureInfo.InvariantCulture),
                                        new List<string>(_resolver.UnresolvedExternSymbols),
                                        true,
                                        pattern!.WidthBits));
                                }

                                resolvedList.Add(CpuResolvedOperand.Integer(0, null));
                            }
                            else
                            {
                                if (isExtern && _request.PassNumber == 2)
                                {
                                    pendingFixups.Add((externExpr!, new List<string>(_resolver.UnresolvedExternSymbols), false, pattern?.WidthBits ?? 16));
                                }

                                var normalizedVal = NormalizeSignedImmediate(exprVal, pattern, mode);
                                resolvedList.Add(CpuResolvedOperand.Integer(normalizedVal, literalNotation));
                            }
                        }
                        else
                        {
                            if (isRelativeTarget)
                            {
                                relativeOperandIndex = i;
                                relativeTargetResolved = false;
                            }

                            // Pass 1 forward reference: resolve as 0 to obtain exact instruction size
                            resolvedList.Add(CpuResolvedOperand.Integer(0, null));
                        }
                        break;

                    default:
                        _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, loc, "Syntax error: unsupported operand kind."), provenance);
                        return;
                }
            }

            var resolvedOperands = new CpuResolvedOperands(resolvedList);
            if (_request.PassNumber == 1)
            {
                var size = _engine._packEncoder.GetSizeBytes(instr, resolvedOperands, _pack, _cpuState);
                if (size > 0)
                {
                    _locationCounter += (uint)size;
                }
            }
            else
            {
                if (relativeOperandIndex >= 0 && branchRule is not null && !relativeIsExtern)
                {
                    if (!relativeTargetResolved)
                    {
                        return;
                    }

                    var instrSize = _engine._packEncoder.GetSizeBytes(instr, resolvedOperands, _pack, _cpuState);
                    var displacement = (long)relativeTargetAddress - ((long)_locationCounter + instrSize);
                    if (displacement < int.MinValue || displacement > int.MaxValue || !branchRule.Reaches((int)displacement))
                    {
                        _bridge.ReportDiagnostic(
                            new Diagnostic(
                                RelativeErrorCode,
                                loc,
                                string.Concat(
                                    "Relative eror: branch '", branchRule.BranchKind, "' cannot reach ",
                                    relativeTargetAddress.ToString(CultureInfo.InvariantCulture), " from ",
                                    _locationCounter.ToString(CultureInfo.InvariantCulture), " (displacement ",
                                    displacement.ToString(CultureInfo.InvariantCulture), " exceeds ",
                                    branchRule.MinDisplacement.ToString(CultureInfo.InvariantCulture), "..",
                                    branchRule.MaxDisplacement.ToString(CultureInfo.InvariantCulture), ").")),
                            provenance);
                        return;
                    }

                    var widthMask = definition is not null && relativeOperandIndex < definition.Operands.Count && definition.Operands[relativeOperandIndex].WidthBits < 32
                        ? (1u << definition.Operands[relativeOperandIndex].WidthBits) - 1u
                        : uint.MaxValue;
                    resolvedList[relativeOperandIndex] = CpuResolvedOperand.Integer(unchecked((uint)displacement) & widthMask, null);
                    resolvedOperands = new CpuResolvedOperands(resolvedList);
                }

                var encoded = _engine._packEncoder.Encode(instr, resolvedOperands, _pack, _cpuState);
                foreach (var d in encoded.Diagnostics)
                {
                    var localized = d.Location.HasValue ? d : new Diagnostic(d.Code, loc, d.Message);
                    _bridge.ReportDiagnostic(localized, provenance);
                    if (_bridge.AbortedByBatchStop) return;
                }

                if (encoded.Bytes.Count > 0)
                {
                    var instrStartOffset = _currentSegment!.Bytes.Count;
                    var bytesArray = encoded.Bytes.ToArray();
                    EmitBytes(bytesArray, loc, lineBytes);

                    // Attach link-time fixups at the trailing operand bytes of the instruction.
                    foreach (var fix in pendingFixups)
                    {
                        var widthBytes = fix.WidthBits == 8 ? 1 : 2;
                        if (bytesArray.Length >= widthBytes)
                        {
                            var patchOffset = instrStartOffset + bytesArray.Length - widthBytes;
                            var pos = new SegmentPosition(_currentSegment.Id, patchOffset);
                            _fixups.Add(new Fixup(pos, fix.WidthBits == 8 ? FixupWidth.Bits8 : FixupWidth.Bits16, fix.IsRelative ? FixupKind.Relative : FixupKind.Absolute, fix.Expr));
                            foreach (var extName in fix.Externs)
                            {
                                RecordExternUseSite(extName, pos);
                            }
                        }
                    }
                }
            }
        }

        private bool TryFindBranchRule(string mnemonic, out BranchRangeRule? rule)
        {
            for (var i = 0; i < _pack.BranchRules.Count; i++)
            {
                var candidate = _pack.BranchRules[i];
                if (candidate is not null && AsciiMnemonic.Equals(candidate.BranchKind, mnemonic))
                {
                    rule = candidate;
                    return true;
                }
            }

            rule = null;
            return false;
        }

        private static bool TryExtractIndirectRegisterName(string? text, out string registerName)
        {
            registerName = string.Empty;
            if (string.IsNullOrEmpty(text) || text.Length < 3 || text[0] != '(' || text[^1] != ')')
            {
                return false;
            }

            registerName = text.Substring(1, text.Length - 2).Trim(' ', '\t');
            return registerName.Length > 0;
        }

        private static bool TryExtractIndexedDisplacementExpression(string? text, out string expression)
        {
            expression = string.Empty;
            if (string.IsNullOrEmpty(text) || text.Length < 4 || text[0] != '(' || text[^1] != ')')
            {
                return false;
            }

            var inner = text.Substring(1, text.Length - 2).Trim(' ', '\t');
            for (var i = 1; i < inner.Length; i++)
            {
                if (inner[i] == '+' || inner[i] == '-')
                {
                    expression = inner.Substring(i).Trim(' ', '\t');
                    return expression.Length > 0;
                }
            }

            return false;
        }

        private static uint NormalizeSignedImmediate(uint value, OperandPattern? pattern, AddressingModeDefinition? mode)
        {
            if (pattern is null || mode is null || mode.Notation != OperandNotationKind.Immediate)
            {
                return value;
            }

            var signed = unchecked((int)value);
            if (pattern.WidthBits == 8 && signed is >= -128 and < 0)
            {
                return value & 0xFFu;
            }

            if (pattern.WidthBits == 16 && signed is >= -32768 and < 0)
            {
                return value & 0xFFFFu;
            }

            return value;
        }

        private EquDependency CurrentDependency => IsCurrentSegmentRelocatable
            ? new EquDependency(_nextSegmentId - 1) : default;

        private bool TryEvaluateExpression(
            string text,
            SourceLocation loc,
            LineProvenance provenance,
            out uint value,
            out bool isExtern,
            out string? externExpression,
            out CpuOperandLiteral? literalNotation,
            bool requireNumber = false, string? aliasKey = null, string? definition = null)
        {
            value = 0;
            isExtern = false;
            externExpression = null;
            literalNotation = null;
            _lastExpressionHasNamespaceRelocation = false;

            var parseOpts = new ExpressionParserOptions(
                multiplicativePrecedence: _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.MultiplicativePrecedence),
                allowPercentLeadingSymbols: _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols));

            var parsed = _engine._expressionParser.Parse(text, parseOpts, loc);
            if (!parsed.Success || parsed.Node is null)
            {
                foreach (var d in parsed.Diagnostics)
                {
                    _bridge.ReportDiagnostic(d, provenance);
                }

                return false;
            }

            if (parsed.Node.Kind == ExpressionNodeKind.NumericLiteral
                && parsed.Node.Literal is { } numLit
                && string.Equals(text.Trim(), numLit.OriginalText, StringComparison.Ordinal))
            {
                literalNotation = ToCpuOperandLiteral(numLit);
            }

            _resolver.SetSite(loc, provenance);
            var ctx = new ExpressionEvaluationContext(_locationCounter, _resolver, (uint)loc.Line);
            var eval = _engine._expressionEvaluator.Evaluate(parsed.Node, ctx);
            _lastExpressionHasNamespaceRelocation =
                _resolver.BoundNames.Values.Any(name =>
                    _namespaceLabelSegments.ContainsKey(name)
                    || _state.ExternalEqus.ContainsKey(name)
                    || _pass1State?.ExternalEqus.ContainsKey(name) == true
                    || _namespaceEquExpressions.ContainsKey(name)
                    || IsRelocatableHiddenLabel(name))
                || (IsCurrentSegmentRelocatable && ContainsCurrentLocation(parsed.Node));
            if (_lastExpressionHasNamespaceRelocation)
            {
                isExtern = true;
                externExpression = FixupText(parsed.Node, loc, aliasKey is not null && _resolver.UnresolvedExternSymbols.Count == 0);
                var dependency = _resolver.Dependency(parsed.Node, CurrentDependency);
                if (requireNumber && (!dependency.IsAbsolute || !eval.IsResolved))
                {
                    if (_request.PassNumber == 2)
                        _bridge.ReportDiagnostic(new Diagnostic(IllegalExpressionCode, loc, RelocationError), provenance);
                    return false;
                }

                if (aliasKey is not null)
                {
                    _state.AliasValues[aliasKey] = eval;
                }
                else if (eval.IsResolved && dependency.IsAbsolute && _resolver.UnresolvedExternSymbols.Count == 0
                    && IsAliasDistance(parsed.Node))
                {
                    isExtern = false;
                    externExpression = null;
                }
                value = eval.IsResolved ? eval.Value : 0;
                return true;
            }

            if (eval.IsResolved)
            {
                if (_request.PassNumber == 2)
                    CaptureFixedExpression(parsed.Node, loc, definition);
                value = eval.Value;
                return true;
            }

            if (_resolver.UnresolvedExternSymbols.Count > 0)
            {
                isExtern = true;
                externExpression = FixupText(parsed.Node, loc);
                value = 0;
                return true;
            }

            return false;
        }

        private bool TryEvaluateExpression(
            string text,
            SourceLocation loc,
            LineProvenance provenance,
            out uint value,
            out bool isExtern,
            out string? externExpression) =>
            TryEvaluateExpression(text, loc, provenance, out value, out isExtern, out externExpression, out _);

        private void DefineSymbol(
            string writtenName,
            SymbolDefinitionKind kind,
            uint value,
            SourceLocation loc,
            LineProvenance provenance)
        {
            _knownSymbols.Add(writtenName);
            var key = DefinitionKey(writtenName, _namespace, _state.ModuleTracker, provenance);
            if (!_state.ModuleTracker.IsModuleOpen && ScopedName.Parse(key).IsQualified)
            {
                _state.ModuleLinkage.DeclarePublic(key, loc);
            }
            var diags = _state.SymbolTable.Define(key, kind, value, loc);
            foreach (var d in diags)
            {
                _bridge.ReportDiagnostic(d, provenance);
            }

            if (kind == SymbolDefinitionKind.Label && _currentSegment is not null)
            {
                var offset = _request.PassNumber == 1
                    ? checked((int)_locationCounter - (_currentSegment.Placement.StartAddress?.Value ?? 0))
                    : _currentSegment.Bytes.Count;
                _labelSegmentPositions[key] = new SegmentPosition(_currentSegment.Id, offset);
            }
        }

        private bool EnsureOrg(SourceLocation loc, LineProvenance provenance)
        {
            if (_hasOrg && _currentSegment is not null)
            {
                return true;
            }

            _bridge.ReportDiagnostic(new Diagnostic(MissingOrgCode, loc, "Missing ORG!"), provenance);
            return false;
        }

        private void StartSegment(SegmentPlacement placement)
        {
            var id = new SegmentId(string.Concat("seg", (_nextSegmentId++).ToString(CultureInfo.InvariantCulture)));
            var seg = new SegmentBuilder(id, placement);
            _segments.Add(seg);
            _currentSegment = seg;
        }

        private void EmitBytes(ReadOnlySpan<byte> bytes, SourceLocation loc, List<byte> lineBytes)
        {
            if (_request.PassNumber == 2 && _currentSegment is not null)
            {
                var startOffset = _currentSegment.Bytes.Count;
                for (var i = 0; i < bytes.Length; i++)
                {
                    _currentSegment.Bytes.Add(bytes[i]);
                    lineBytes.Add(bytes[i]);
                }

                if (bytes.Length > 0)
                {
                    var pos = new SegmentPosition(_currentSegment.Id, startOffset);
                    if (!_sourceMap.ContainsKey(pos))
                    {
                        _sourceMap.Add(pos, loc);
                    }
                }
            }

            _locationCounter += (uint)bytes.Length;
        }

        private void RecordFixup(FixupWidth width, FixupKind kind, string expressionText, List<string> externNames)
        {
            if (_currentSegment is null)
            {
                return;
            }

            var pos = new SegmentPosition(_currentSegment.Id, _currentSegment.Bytes.Count);
            _fixups.Add(new Fixup(pos, width, kind, expressionText));
            foreach (var name in externNames)
            {
                RecordExternUseSite(name, pos);
            }
        }

        private void RecordExternUseSite(string externName, SegmentPosition position)
        {
            if (!_externUseSites.TryGetValue(externName, out var list))
            {
                list = new List<SegmentPosition>();
                _externUseSites.Add(externName, list);
            }

            list.Add(position);
        }

        private bool TryEncodeStringBytes(string text, SourceLocation loc, LineProvenance provenance, out byte[] bytes)
        {
            try
            {
                var encoding = Encoding.GetEncoding(
                    _request.Configuration.StringLiteralEncodingCodePage,
                    EncoderFallback.ExceptionFallback,
                    DecoderFallback.ExceptionFallback);
                bytes = encoding.GetBytes(text);
                return true;
            }
            catch (EncoderFallbackException ex)
            {
                _bridge.ReportDiagnostic(
                    new Diagnostic(IllegalStringCode, loc, string.Concat("Illegal string: character cannot be encoded in code page ", _request.Configuration.StringLiteralEncodingCodePage.ToString(CultureInfo.InvariantCulture), " (", ex.Message, ").")),
                    provenance);
                bytes = Array.Empty<byte>();
                return false;
            }
            catch (ArgumentException ex)
            {
                _bridge.ReportDiagnostic(
                    new Diagnostic(IllegalStringCode, loc, string.Concat("Illegal string: unsupported encoding (", ex.Message, ").")),
                    provenance);
                bytes = Array.Empty<byte>();
                return false;
            }
        }

        private bool TryFindConditionCode(string name, out uint code)
        {
            foreach (var cc in _pack.ConditionCodes)
            {
                if (AsciiMnemonic.Equals(cc.Name, name))
                {
                    code = (uint)cc.Code;
                    return true;
                }
            }

            code = 0;
            return false;
        }

        private static CpuAssemblyState CreateInitialCpuState(ResolvedCpuPack pack) =>
            CpuAssemblyState.FromInitialValues(pack.StateVariables);

        private static CpuBranchPolicy MapBranchPolicy(SessionBranchPolicy policy) =>
            policy switch
            {
                SessionBranchPolicy.Auto => CpuBranchPolicy.Automatic,
                SessionBranchPolicy.Relative => CpuBranchPolicy.Relative,
                SessionBranchPolicy.Absolute => CpuBranchPolicy.Absolute,
                _ => CpuBranchPolicy.Automatic
            };

        private static CpuOperandLiteral ToCpuOperandLiteral(NumericLiteral literal)
        {
            var raw = literal.OriginalText;
            if (raw.StartsWith('$'))
            {
                return new CpuOperandLiteral(literal.Value, raw, radix: 16, digits: raw.Length - 1, hasPrefix: true, hasSuffix: false);
            }

            if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return new CpuOperandLiteral(literal.Value, raw, radix: 16, digits: raw.Length - 2, hasPrefix: true, hasSuffix: false);
            }

            if (raw.EndsWith('H') || raw.EndsWith('h'))
            {
                return new CpuOperandLiteral(literal.Value, raw, radix: 16, digits: raw.Length - 1, hasPrefix: false, hasSuffix: true);
            }

            if (raw.StartsWith('%'))
            {
                return new CpuOperandLiteral(literal.Value, raw, radix: 2, digits: raw.Length - 1, hasPrefix: true, hasSuffix: false);
            }

            if (raw.EndsWith('B') || raw.EndsWith('b'))
            {
                return new CpuOperandLiteral(literal.Value, raw, radix: 2, digits: raw.Length - 1, hasPrefix: false, hasSuffix: true);
            }

            return new CpuOperandLiteral(literal.Value, raw, radix: 10, digits: raw.Length, hasPrefix: false, hasSuffix: false);
        }
    }
}
