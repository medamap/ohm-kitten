using OhmKitten.Common.Domain;

namespace OhmKitten.Symbols.Domain;

/// <summary>
/// The single-pass PUBLIC/EXTRN declaration sets (design §2.1 R2): which
/// names this pass exports to other modules and which it imports. Names are
/// kept exactly as declared (opaque text; scope spellings read through
/// <see cref="ScopedName"/> by the caller) with their first declaration
/// position. Repeat declarations are idempotent and clean (provisional: no
/// canonical rule against them); matching EXTRN names against other modules'
/// PUBLIC names, and OHM-SYM-003, belong to the Linker ticket. Name matching
/// is an exact ordinal comparison (provisional, as with the symbol table).
/// Snapshots come out sorted by name (design §5.2). This linkage is mutable
/// session state for one pass and is not thread-safe.
/// </summary>
public sealed class ModuleLinkage
{
    private readonly Dictionary<string, SourceLocation?> _publics = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SourceLocation?> _externs = new(StringComparer.Ordinal);

    /// <summary>Gets how many PUBLIC names are currently declared.</summary>
    public int PublicCount => _publics.Count;

    /// <summary>Gets how many EXTRN names are currently declared.</summary>
    public int ExternCount => _externs.Count;

    /// <summary>
    /// Declares one PUBLIC name. A repeat declaration keeps the first position
    /// and stays clean.
    /// </summary>
    /// <param name="name">The exact name text; never null or blank.</param>
    /// <param name="location">The declaration position, when known.</param>
    public void DeclarePublic(string name, SourceLocation? location)
    {
        Declare(_publics, name, location, nameof(name));
    }

    /// <summary>
    /// Declares one EXTRN name. A repeat declaration keeps the first position
    /// and stays clean.
    /// </summary>
    /// <param name="name">The exact name text; never null or blank.</param>
    /// <param name="location">The declaration position, when known.</param>
    public void DeclareExtern(string name, SourceLocation? location)
    {
        Declare(_externs, name, location, nameof(name));
    }

    /// <summary>Checks one name against the PUBLIC set without recording anything.</summary>
    /// <param name="name">The exact name text; never null.</param>
    /// <returns>True when the name is declared PUBLIC.</returns>
    public bool IsPublic(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return !string.IsNullOrWhiteSpace(name) && _publics.ContainsKey(name);
    }

    /// <summary>Checks one name against the EXTRN set without recording anything.</summary>
    /// <param name="name">The exact name text; never null.</param>
    /// <returns>True when the name is declared EXTRN.</returns>
    public bool IsExtern(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return !string.IsNullOrWhiteSpace(name) && _externs.ContainsKey(name);
    }

    /// <summary>Gets one snapshot per PUBLIC name, sorted by name.</summary>
    /// <returns>The PUBLIC declarations in name order.</returns>
    public IReadOnlyList<LinkageDeclaration> GetPublicDeclarations()
    {
        return Snapshot(_publics);
    }

    /// <summary>Gets one snapshot per EXTRN name, sorted by name.</summary>
    /// <returns>The EXTRN declarations in name order.</returns>
    public IReadOnlyList<LinkageDeclaration> GetExternDeclarations()
    {
        return Snapshot(_externs);
    }

    private static void Declare(
        Dictionary<string, SourceLocation?> declarations,
        string name,
        SourceLocation? location,
        string parameterName)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A linkage name must not be blank.", parameterName);
        }

        if (location.HasValue && !location.Value.IsValid)
        {
            throw new ArgumentException("A declaration location must be valid when supplied.", nameof(location));
        }

        if (!declarations.ContainsKey(name))
        {
            declarations.Add(name, location);
        }
    }

    private static IReadOnlyList<LinkageDeclaration> Snapshot(Dictionary<string, SourceLocation?> declarations)
    {
        if (declarations.Count == 0)
        {
            return Array.Empty<LinkageDeclaration>();
        }

        var names = new List<string>(declarations.Keys);
        names.Sort(StringComparer.Ordinal);

        var snapshots = new List<LinkageDeclaration>(names.Count);
        foreach (var name in names)
        {
            snapshots.Add(new LinkageDeclaration(name, declarations[name]));
        }

        return snapshots;
    }
}
