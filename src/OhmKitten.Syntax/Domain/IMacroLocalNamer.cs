using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The resolution port to macro-local identity. The expander rewrites "?n"
/// spellings through this port at expansion time; Symbols owns the spelling
/// rule and the (definition, expansion, local) identity, so the session
/// adapter over Symbols supplies the implementation (design §2.2), mirroring
/// <see cref="ISymbolResolver"/>.
/// </summary>
public interface IMacroLocalNamer
{
    /// <summary>
    /// Rewrites one written local name ("?n") to its expanded spelling for
    /// one expansion occurrence.
    /// </summary>
    /// <param name="definitionId">The expanded definition; always valid.</param>
    /// <param name="expansionId">The expansion occurrence; always valid.</param>
    /// <param name="localName">The written name ("?n"); never null or blank.</param>
    /// <returns>The expanded spelling; never null.</returns>
    string RewriteLocal(MacroDefinitionId definitionId, ExpansionId expansionId, string localName);
}
