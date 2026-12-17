using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>
/// Expands macro calls and repeat blocks over parsed lines. Definitions are
/// collected in a first pass (a later definition silently wins) and expanded
/// in a second pass, so forward references resolve; only this service and
/// the session know the two passes exist. Expanded lines extend the incoming
/// provenance chain instead of taking a single span.
/// </summary>
public interface IMacroExpander
{
    /// <summary>
    /// Expands one line sequence: definitions are consumed, calls and REPT
    /// blocks emit substituted lines with extended chains, and all other
    /// lines pass through untouched.
    /// </summary>
    /// <param name="lines">The input lines with incoming chains; never null.</param>
    /// <param name="namer">The macro-local rewrite port; never null.</param>
    /// <returns>The expanded lines and diagnostics in emission order.</returns>
    MacroExpansionResult Expand(IReadOnlyList<ExpandedLineNode> lines, IMacroLocalNamer namer);
}
