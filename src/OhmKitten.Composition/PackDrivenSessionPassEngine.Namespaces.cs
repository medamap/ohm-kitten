using System.Globalization;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Composition;

internal sealed partial class PackDrivenSessionPassEngine
{
    // Only a proven absolute expression can be pruned. Keep unsupported
    // combinations for the pass-two diagnostic, even inside larger expressions.
    private readonly record struct EquDependency(int? Segment, bool Invalid = false, bool FixedLocation = false)
    {
        public bool IsAbsolute => this == Absolute || FixedLocation;
        public static EquDependency Absolute => default;
        public static EquDependency Unsupported => new(null, Invalid: true);
    }

    private static EquDependency GetDependency(ExpressionNode node, EquDependency currentLocation,
        Func<string, EquDependency> symbol)
    {
        switch (node.Kind)
        {
            case ExpressionNodeKind.CurrentLocation:
                return currentLocation;
            case ExpressionNodeKind.SymbolReference:
                return symbol(node.Name!);
            case ExpressionNodeKind.UnaryOperation:
                var operand = GetDependency(node.Operand!, currentLocation, symbol);
                if (node.OperatorToken == "+") return operand;
                return operand.IsAbsolute ? EquDependency.Absolute : EquDependency.Unsupported;
            case ExpressionNodeKind.BinaryOperation:
                var left = GetDependency(node.Left!, currentLocation, symbol);
                var right = GetDependency(node.Right!, currentLocation, symbol);
                if (left.Invalid || right.Invalid) return EquDependency.Unsupported;
                // Fixed ORG makes $ an absolute addend, but its distance
                // from a label in the same segment is still constant.
                return node.OperatorToken switch
                {
                    "-" when left.Segment == right.Segment => EquDependency.Absolute,
                    "+" or "-" when right.IsAbsolute => left,
                    "+" when left.IsAbsolute => right,
                    _ when left.IsAbsolute && right.IsAbsolute => EquDependency.Absolute,
                    _ => EquDependency.Unsupported,
                };
            default:
                return default;
        }
    }

    private sealed partial class PassRunner
    {
        private const string RelocatableLocationMarkerPrefix = "..__LLOC_";

        // Index the filtered, expanded lines before evaluating any operands. A later
        // definition can make even a backward reference ambiguous.
        private readonly Dictionary<(string File, string Name), string?> _localNames = new();
        private readonly HashSet<string> _definedNames = new(StringComparer.Ordinal);
        private readonly HashSet<string> _baseNames = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _namespaceLabelSegments = new(StringComparer.Ordinal);
        private readonly Dictionary<string, EquDependency> _objectDependencies = new(StringComparer.Ordinal);
        private readonly HashSet<string> _namespaceEquNames = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _namespaceEquExpressions = new(StringComparer.Ordinal);
        private readonly Dictionary<string, SegmentPosition> _relocatableLocationMarkers = new(StringComparer.Ordinal);
        // A valid formula may have no representable object position. Diagnose only on export.
        private readonly Dictionary<string, SymbolValue?> _resolvedNamespaceEquValues = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (SourceLocation Location, LineProvenance Provenance, EquDependency CurrentLocation)> _namespaceEquSites = new(StringComparer.Ordinal);
        private bool _lastExpressionHasNamespaceRelocation;
        private string? _namespace;

        private static string DefinitionKey(string name, string? group, ModuleTracker modules, LineProvenance provenance)
        {
            if (group is null || modules.IsModuleOpen || MacroLocalSyntax.TryParseRewritten(name, out _))
            {
                return ResolveStorageKey(name, modules, provenance);
            }

            return ScopedName.Parse(name).ToStorageKey(group);
        }

        private void IndexDefinition(
            ExpandedLineNode expanded,
            string? group,
            ModuleTracker modules,
            int segment,
            bool currentSegmentRelocatable)
        {
            var line = expanded.Line;
            var name = line.Symbol!;
            var key = DefinitionKey(name, group, modules, expanded.Provenance);
            _knownSymbols.Add(key);
            _definedNames.Add(key);
            if (modules.IsModuleOpen || MacroLocalSyntax.TryParseRewritten(name, out _))
            {
                return;
            }

            var scoped = ScopedName.Parse(key);
            var local = (line.Location.SourceName, scoped.BaseName);
            _baseNames.Add(scoped.BaseName);
            _knownSymbols.Add(scoped.BaseName);
            if (_localNames.TryGetValue(local, out var existing) && existing != key)
            {
                _localNames[local] = null;
            }
            else
            {
                _localNames[local] = key;
            }

            if (scoped.IsQualified && !IsEquOrAsetLine(line))
            {
                _namespaceLabelSegments[key] = segment;
                _objectDependencies[key] = new EquDependency(segment);
                if (currentSegmentRelocatable) _state.Dependencies[key] = new EquDependency(segment);
            }
            else if (scoped.IsQualified && TryGetEquExpression(line, out var expression))
            {
                _namespaceEquNames.Add(key);
                _namespaceEquSites[key] = (line.Location, expanded.Provenance,
                    new EquDependency(segment, FixedLocation: !currentSegmentRelocatable));
                var options = new ExpressionParserOptions(
                    _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.MultiplicativePrecedence),
                    _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols));
                var parsed = _engine._expressionParser.Parse(expression, options, line.Location);
                if (parsed.Node is not null)
                {
                    _namespaceEquExpressions[key] = expression;
                }
            }
        }

        private bool TryGetEquExpression(LineNode line, out string expression)
        {
            expression = string.Empty;
            if (line.Statements.Count == 0)
            {
                return false;
            }

            var options = new PseudoInstructionParserOptions(
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ColonAsDataSeparator),
                _request.Configuration.StringLiteralEncodingCodePage);
            if (_engine._pseudoInstructionParser.TryParse(
                    line.Statements[0], line.Location.SourceName, line.Location.Line, options, out var result)
                && result is not null
                && result.Node.Kind == PseudoInstructionKind.Equ
                && result.Node.Operands.Count == 1)
            {
                expression = result.Node.Operands[0].Text;
                return true;
            }

            return false;
        }

        private bool ValidNamespace(PseudoInstructionNode node) =>
            node.Operands.Count == 1
            && node.Operands[0].Text is { Length: > 0 } name
            && !name.Contains(':')
            && LineSymbolSyntax.TryValidate(name,
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols), out _);

        private bool IsCurrentSegmentRelocatable =>
            _currentSegment?.Placement.Kind == SegmentPlacementKind.Relocatable;

        private EquDependency GetEquDependency(string name, HashSet<string> expandingEqus, bool numeric = false)
        {
            if (!_namespaceEquExpressions.TryGetValue(name, out var expression)
                || !_namespaceEquSites.TryGetValue(name, out var site)
                || !expandingEqus.Add(name))
            {
                return default;
            }

            var options = new ExpressionParserOptions(
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.MultiplicativePrecedence),
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols));
            var parsed = _engine._expressionParser.Parse(expression, options, site.Location);
            var dependency = parsed.Node is null
                ? default
                : GetExpressionDependency(parsed.Node, site.Location.SourceName, site.CurrentLocation, expandingEqus, numeric);
            expandingEqus.Remove(name);
            return dependency;
        }

        private EquDependency GetExpressionDependency(
            ExpressionNode node,
            string sourceName,
            EquDependency currentLocation,
            HashSet<string> expandingEqus, bool numeric)
        {
            return GetDependency(node, currentLocation, name =>
            {
                var reference = ResolveNamespaceEquReference(sourceName, name);
                if (reference is null) return default;
                return _namespaceLabelSegments.TryGetValue(reference, out var segment)
                    && (!numeric || _state.Dependencies.ContainsKey(reference))
                    ? new EquDependency(segment)
                    : GetEquDependency(reference, expandingEqus, numeric);
            });
        }

        private string? ResolveNamespaceEquReference(string sourceName, string writtenName)
        {
            var scoped = ScopedName.Parse(writtenName);
            if (scoped.IsQualified || scoped.IsGlobalEscape)
            {
                return scoped.ToStorageKey(null);
            }

            return _localNames.TryGetValue((sourceName, scoped.BaseName), out var local)
                ? local
                : writtenName;
        }

        private void PruneNonRelocatableNamespaceEquExpressions()
        {
            // Classify numeric reads separately from object fixups. Fixed labels
            // have a known origin even when their object references need relocation.
            foreach (var name in _namespaceEquExpressions.Keys)
            {
                _state.Dependencies[name] = GetEquDependency(name, new HashSet<string>(StringComparer.Ordinal), numeric: true);
            }

            foreach (var name in _namespaceEquExpressions.Keys.ToArray())
            {
                var dependency = GetEquDependency(name, new HashSet<string>(StringComparer.Ordinal));
                _objectDependencies[name] = dependency;
                if (dependency.IsAbsolute)
                {
                    _namespaceEquExpressions.Remove(name);
                    _namespaceEquSites.Remove(name);
                }
            }

            foreach (var name in _namespaceEquSites.Keys.Where(name => !_namespaceEquExpressions.ContainsKey(name)).ToArray())
            {
                _namespaceEquSites.Remove(name);
            }
        }

        private static bool ContainsCurrentLocation(ExpressionNode node) => node.Kind switch
        {
            ExpressionNodeKind.CurrentLocation => true,
            ExpressionNodeKind.UnaryOperation => ContainsCurrentLocation(node.Operand!),
            ExpressionNodeKind.BinaryOperation =>
                ContainsCurrentLocation(node.Left!) || ContainsCurrentLocation(node.Right!),
            _ => false
        };

        // A fixed alias exports an absolute address, while a label can be rebased
        // by IgnoreSingleOrg. Cancel their common origin before emitting a fixup.
        private bool IsAliasDistance(ExpressionNode node) =>
            _resolver.BoundNames.Values.Any(_namespaceEquExpressions.ContainsKey)
            && GetDependency(node, new EquDependency(_nextSegmentId - 1), name =>
                _objectDependencies.GetValueOrDefault(_resolver.BoundNames.GetValueOrDefault(name, name))).IsAbsolute;

        private void ResolveNamespaceEquValues()
        {
            foreach (var pair in _namespaceEquExpressions)
            {
                if (_state.ExternalEqus.ContainsKey(pair.Key)) continue;

                if (TryCreateNamespaceEquValue(pair.Value, out var value))
                {
                    _resolvedNamespaceEquValues[pair.Key] = value;
                    continue;
                }

                if (_namespaceEquSites.TryGetValue(pair.Key, out var site))
                {
                    _bridge.ReportDiagnostic(
                        new Diagnostic(SyntaxErrorCode, site.Location,
                            "A namespace EQU must resolve to one relocatable label plus an absolute value."),
                        site.Provenance);
                }
            }
        }

        private bool TryParseRelocation(string expression, out RelocationValue relocation)
        {
            var options = new ExpressionParserOptions(
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.MultiplicativePrecedence),
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols));
            var parsed = _engine._expressionParser.Parse(expression, options);
            relocation = default;
            return parsed.Node is not null
                && TryGetRelocationValue(parsed.Node, new HashSet<string>(StringComparer.Ordinal), out relocation);
        }

        private bool TryCreateNamespaceEquValue(string expression, out SymbolValue? value)
        {
            if (TryParseRelocation(expression, out var relocation))
            {
                if (relocation.Position is { } position)
                {
                    var offset = position.Offset + relocation.Addend;
                    var segment = _segments.Find(s => s.Id == position.SegmentId);
                    if (segment?.Placement.StartAddress is { } start)
                    {
                        value = new SymbolValue.Absolute(start.Value + offset);
                        return true;
                    }

                    value = segment is not null && offset >= 0 && offset <= segment.Bytes.Count
                        ? new SymbolValue.InSegment(new SegmentPosition(position.SegmentId, (int)offset))
                        : null;
                    return true;
                }
                else
                {
                    value = new SymbolValue.Absolute(relocation.Addend);
                    return true;
                }
            }

            value = null;
            return false;
        }

        private RelocationValue FoldFixedPosition(RelocationValue value)
        {
            if (value.Position is { } position
                && _segments.Find(s => s.Id == position.SegmentId)?.Placement.StartAddress is { } start)
            {
                return new RelocationValue(null, start.Value + position.Offset + value.Addend);
            }

            return value;
        }

        private bool TryGetRelocationValue(
            ExpressionNode node,
            HashSet<string> expandingEqus,
            out RelocationValue value)
        {
            if ((node.Kind is ExpressionNodeKind.UnaryOperation or ExpressionNodeKind.BinaryOperation)
                && TryEvaluateConstant(node, out var constant))
            {
                value = new RelocationValue(null, ToSignedValue(constant));
                return true;
            }

            switch (node.Kind)
            {
                case ExpressionNodeKind.NumericLiteral:
                    value = new RelocationValue(null, ToSignedValue(node.Literal!.Value.Value));
                    return true;
                case ExpressionNodeKind.SymbolReference:
                    if (_labelSegmentPositions.TryGetValue(node.Name!, out var labelPosition)
                        || _relocatableLocationMarkers.TryGetValue(node.Name!, out labelPosition))
                    {
                        value = new RelocationValue(labelPosition, 0);
                        return true;
                    }

                    if (_namespaceEquExpressions.TryGetValue(node.Name!, out var aliasExpression)
                        && expandingEqus.Add(node.Name!))
                    {
                        var options = new ExpressionParserOptions(
                            _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.MultiplicativePrecedence),
                            _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols));
                        var parsed = _engine._expressionParser.Parse(aliasExpression, options);
                        if (parsed.Node is not null
                            && TryGetRelocationValue(parsed.Node, expandingEqus, out var aliasValue))
                        {
                            value = aliasValue;
                            expandingEqus.Remove(node.Name!);
                            return true;
                        }

                        expandingEqus.Remove(node.Name!);
                    }

                    // Failed expansion (including a cycle) must never fall through
                    // to the phase-check placeholder.
                    if (!_namespaceEquExpressions.ContainsKey(node.Name!)
                        && _resolver.TryResolveKnownValue(node.Name!, out var symbolValue))
                    {
                        value = new RelocationValue(null, ToSignedValue(symbolValue));
                        return true;
                    }

                    value = default;
                    return false;
                case ExpressionNodeKind.LineNumber:
                    value = new RelocationValue(null, 0);
                    return true;
                case ExpressionNodeKind.UnaryOperation:
                    if (node.OperatorToken == "+"
                        && TryGetRelocationValue(node.Operand!, expandingEqus, out var operand))
                    {
                        value = operand;
                        return true;
                    }

                    value = default;
                    return false;
                case ExpressionNodeKind.BinaryOperation:
                    if (!TryGetRelocationValue(node.Left!, expandingEqus, out var left)
                        || !TryGetRelocationValue(node.Right!, expandingEqus, out var right))
                    {
                        value = default;
                        return false;
                    }

                    // A fixed address can serve as an absolute addend. For subtraction
                    // within one segment, keep both offsets and cancel the origin.
                    if (left.Position is { } leftPosition && right.Position is { } rightPosition
                        && (node.OperatorToken == "+"
                            || (node.OperatorToken == "-" && leftPosition.SegmentId != rightPosition.SegmentId)))
                    {
                        left = FoldFixedPosition(left);
                        right = FoldFixedPosition(right);
                    }

                    if (node.OperatorToken == "+")
                    {
                        if (left.Position.HasValue && right.Position.HasValue)
                        {
                            value = default;
                            return false;
                        }

                        value = left.Position.HasValue
                            ? new RelocationValue(left.Position, left.Addend + right.Addend)
                            : right.Position.HasValue
                                ? new RelocationValue(right.Position, left.Addend + right.Addend)
                                : new RelocationValue(null, left.Addend + right.Addend);
                        return true;
                    }

                    if (node.OperatorToken == "-")
                    {
                        if (left.Position.HasValue && right.Position.HasValue)
                        {
                            if (left.Position.Value.SegmentId != right.Position.Value.SegmentId)
                            {
                                value = default;
                                return false;
                            }

                            value = new RelocationValue(
                                null,
                                left.Position.Value.Offset + left.Addend - right.Position.Value.Offset - right.Addend);
                            return true;
                        }

                        if (!left.Position.HasValue && right.Position.HasValue)
                        {
                            value = default;
                            return false;
                        }

                        value = new RelocationValue(
                            left.Position,
                            left.Addend - right.Addend);
                        return true;
                    }

                    value = default;
                    return false;
                default:
                    value = default;
                    return false;
            }
        }

        private bool TryEvaluateConstant(ExpressionNode node, out uint value)
        {
            var result = _engine._expressionEvaluator.Evaluate(
                node,
                new ExpressionEvaluationContext(0, UnresolvedSymbolResolver.Instance, 0));
            value = result.IsResolved ? result.Value : 0;
            return result.IsResolved;
        }

        private static long ToSignedValue(uint value) => unchecked((int)value);

        private string FixupSymbolText(string name)
        {
            var boundName = _resolver.BoundNames.TryGetValue(name, out var bound) ? bound : name;
            if (_state.ExternalEqus.TryGetValue(boundName, out var alias)
                || (_pass1State is not null && _pass1State.ExternalEqus.TryGetValue(boundName, out alias)))
            {
                _resolver.UnresolvedExternSymbols.AddRange(alias.Names);
                return alias.Expression;
            }

            if (TryGetHiddenLabel(boundName, out var hidden))
            {
                return hidden.RelocatablePosition is { } position
                    ? RelocatableLocationFixupText(position)
                    : hidden.Address.ToString(CultureInfo.InvariantCulture);
            }

            if (_namespaceLabelSegments.ContainsKey(boundName) || _namespaceEquNames.Contains(boundName))
            {
                return boundName;
            }

            if (_resolver.TryResolveKnownValue(boundName, out var value))
            {
                return ToSignedValue(value).ToString(CultureInfo.InvariantCulture);
            }

            return boundName;
        }

        private string CurrentLocationFixupText(bool preservePosition)
        {
            if (_currentSegment is null || (!preservePosition && !IsCurrentSegmentRelocatable))
            {
                return _locationCounter.ToString(CultureInfo.InvariantCulture);
            }

            var offset = checked((int)_locationCounter - (_currentSegment.Placement.StartAddress?.Value ?? 0));
            return RelocatableLocationFixupText(new SegmentPosition(_currentSegment.Id, offset));
        }

        private string RelocatableLocationFixupText(SegmentPosition position)
        {
            var name = string.Concat(
                RelocatableLocationMarkerPrefix,
                position.SegmentId.Value,
                "_",
                position.Offset.ToString(CultureInfo.InvariantCulture));
            var suffix = 0;
            while (_knownSymbols.Contains(name) || _relocatableLocationMarkers.ContainsKey(name))
            {
                name = string.Concat(
                    RelocatableLocationMarkerPrefix,
                    position.SegmentId.Value,
                    "_",
                    position.Offset.ToString(CultureInfo.InvariantCulture),
                    "_",
                    (++suffix).ToString(CultureInfo.InvariantCulture));
            }

            _relocatableLocationMarkers[name] = position;
            return name;
        }

        private string BindReference(string name, SourceLocation loc, LineProvenance provenance)
        {
            if (name.StartsWith(HiddenLabelPrefix, StringComparison.Ordinal)
                || MacroLocalSyntax.TryParseRewritten(name, out _))
            {
                return name;
            }

            var scoped = ScopedName.Parse(name);
            if (scoped.IsQualified)
            {
                if (!_definedNames.Contains(name))
                {
                    _state.ModuleLinkage.DeclareExtern(name, loc);
                }

                return name;
            }

            if (scoped.IsGlobalEscape)
            {
                return name;
            }

            if (!_request.Configuration.StrictNamespaces)
            {
                if (_state.ModuleTracker.IsModuleOpen
                    && _definedNames.Contains(ResolveStorageKey(name, _state.ModuleTracker, provenance)))
                {
                    return name;
                }

                if (_localNames.TryGetValue((loc.SourceName, name), out var key))
                {
                    if (key is not null)
                    {
                        return key;
                    }

                    _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, loc,
                        $"Ambiguous operand '{name}'. Qualify it as <namespace>::{name}."), provenance);
                    return name;
                }

                if (!_baseNames.Contains(name) && (_namespace is null || _state.ModuleLinkage.IsExtern(name)))
                {
                    return name;
                }
            }

            _bridge.ReportDiagnostic(new Diagnostic(SyntaxErrorCode, loc,
                $"Unknown Operand Namespace: qualify '{name}'."), provenance);
            return name;
        }

        // Serialize the parsed tree so inferred names survive object serialization.
        // Parentheses preserve the source's precedence switch at link time.
        private string FixupText(ExpressionNode node, SourceLocation loc, bool preservePosition = false) => node.Kind switch
        {
            ExpressionNodeKind.SymbolReference => FixupSymbolText(node.Name!),
            ExpressionNodeKind.NumericLiteral => node.Literal!.Value.OriginalText,
            ExpressionNodeKind.CurrentLocation => CurrentLocationFixupText(preservePosition),
            ExpressionNodeKind.LineNumber => loc.Line.ToString(CultureInfo.InvariantCulture),
            ExpressionNodeKind.UnaryOperation => $"{node.OperatorToken}({FixupText(node.Operand!, loc, preservePosition)})",
            ExpressionNodeKind.BinaryOperation =>
                $"({FixupText(node.Left!, loc, preservePosition)}{node.OperatorToken}{FixupText(node.Right!, loc, preservePosition)})",
            _ => throw new InvalidOperationException("Unexpected numeric expression node.")
        };

        private readonly record struct RelocationValue(SegmentPosition? Position, long Addend);

        private sealed class UnresolvedSymbolResolver : ISymbolResolver
        {
            public static UnresolvedSymbolResolver Instance { get; } = new();

            public ExpressionValue ResolveSymbol(string name) => ExpressionValue.Unresolved();
        }
    }
}
