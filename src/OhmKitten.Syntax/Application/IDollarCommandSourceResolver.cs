using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>
/// Resolves one $INCLUDE/$CHAIN node to source text through an
/// <see cref="ISourceStore"/> (design §7.2). The resolver is stateless: the
/// caller supplies the nesting depth as a <see cref="SourceResolutionContext"/>
/// value, and usage violations travel as OHM-CMD-001 diagnostics. Nodes of any
/// other $-command kind are left for later stages.
/// </summary>
public interface IDollarCommandSourceResolver
{
    /// <summary>
    /// Resolves one $INCLUDE/$CHAIN node against a source store. Constraint
    /// checks run before the store lookup; a resolved name always yields its
    /// text, and every failure yields at least one diagnostic.
    /// </summary>
    /// <param name="command">The $-command node; must not be null.</param>
    /// <param name="context">The nesting depth of the command.</param>
    /// <param name="store">The source supply port; must not be null.</param>
    /// <param name="location">The command head location for diagnostics.</param>
    /// <param name="result">The resolved text or failure on a match; null otherwise.</param>
    /// <returns>True when the node is $INCLUDE or $CHAIN.</returns>
    bool TryResolve(
        DollarCommandNode command,
        SourceResolutionContext context,
        ISourceStore store,
        SourceLocation location,
        out SourceResolutionResult? result);
}
