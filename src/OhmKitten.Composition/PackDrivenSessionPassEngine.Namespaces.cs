using System.Globalization;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Composition;

internal sealed partial class PackDrivenSessionPassEngine
{
    private sealed partial class PassRunner
    {
        // Index the filtered, expanded lines before evaluating any operands. A later
        // definition can make even a backward reference ambiguous.
        private readonly Dictionary<(string File, string Name), string?> _localNames = new();
        private readonly HashSet<string> _definedNames = new(StringComparer.Ordinal);
        private readonly HashSet<string> _baseNames = new(StringComparer.Ordinal);
        private readonly HashSet<string> _namespaceLabels = new(StringComparer.Ordinal);
        private string? _namespace;

        private static string DefinitionKey(string name, string? group, ModuleTracker modules, LineProvenance provenance)
        {
            if (group is null || modules.IsModuleOpen || MacroLocalSyntax.TryParseRewritten(name, out _))
            {
                return ResolveStorageKey(name, modules, provenance);
            }

            return ScopedName.Parse(name).ToStorageKey(group);
        }

        private void IndexDefinition(ExpandedLineNode expanded, string? group, ModuleTracker modules)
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
                _namespaceLabels.Add(key);
            }
        }

        private bool ValidNamespace(PseudoInstructionNode node) =>
            node.Operands.Count == 1
            && node.Operands[0].Text is { Length: > 0 } name
            && !name.Contains(':')
            && LineSymbolSyntax.TryValidate(name,
                _bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowPercentLeadingSymbols), out _);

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
                        $"Ambiguous operand '{name}'. Qualify it as NAMESPACE::{name}."), provenance);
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
        private string FixupText(ExpressionNode node, SourceLocation loc) => node.Kind switch
        {
            ExpressionNodeKind.SymbolReference => _resolver.BoundNames[node.Name!],
            ExpressionNodeKind.NumericLiteral => node.Literal!.Value.OriginalText,
            ExpressionNodeKind.CurrentLocation => _locationCounter.ToString(CultureInfo.InvariantCulture),
            ExpressionNodeKind.LineNumber => loc.Line.ToString(CultureInfo.InvariantCulture),
            ExpressionNodeKind.UnaryOperation => $"{node.OperatorToken}({FixupText(node.Operand!, loc)})",
            ExpressionNodeKind.BinaryOperation =>
                $"({FixupText(node.Left!, loc)}{node.OperatorToken}{FixupText(node.Right!, loc)})",
            _ => throw new InvalidOperationException("Unexpected numeric expression node.")
        };
    }
}
