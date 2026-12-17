using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// One collected macro definition: its table identifier, its name, its body
/// lines between MACRO and ENDM (kept as parsed line nodes with symbols,
/// statements, comments, and positions), and its header position. A
/// redefinition replaces the table entry and takes a fresh identifier.
/// </summary>
public sealed record MacroDefinition
{
    private MacroDefinition(
        MacroDefinitionId id,
        string name,
        IReadOnlyList<LineNode> bodyLines,
        SourceLocation headerLocation)
    {
        Id = id;
        Name = name;
        BodyLines = bodyLines;
        HeaderLocation = headerLocation;
    }

    /// <summary>The table identifier; fresh for every definition.</summary>
    public MacroDefinitionId Id { get; }

    /// <summary>The macro name exactly as defined; never blank.</summary>
    public string Name { get; }

    /// <summary>The body lines in source order; never null, possibly empty.</summary>
    public IReadOnlyList<LineNode> BodyLines { get; }

    /// <summary>The MACRO header position.</summary>
    public SourceLocation HeaderLocation { get; }

    /// <summary>Returns false for a missing definition; every constructed one is valid.</summary>
    public bool IsValid =>
        Id.IsValid
        && Name is not null
        && Name.Length != 0
        && BodyLines is not null
        && HeaderLocation.IsValid;

    /// <summary>Creates one macro definition from its already-separated parts.</summary>
    /// <param name="id">The table identifier; must be valid.</param>
    /// <param name="name">The macro name; must not be blank.</param>
    /// <param name="bodyLines">The body lines in source order; must not be null.</param>
    /// <param name="headerLocation">The MACRO header position; must be valid.</param>
    public static MacroDefinition FromParts(
        MacroDefinitionId id,
        string name,
        IReadOnlyList<LineNode> bodyLines,
        SourceLocation headerLocation)
    {
        if (!id.IsValid)
        {
            throw new ArgumentException("A macro definition requires a valid identifier.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A macro definition requires a non-blank name.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(bodyLines);

        if (!headerLocation.IsValid)
        {
            throw new ArgumentException("A macro definition requires a valid header location.", nameof(headerLocation));
        }

        return new MacroDefinition(id, name, bodyLines, headerLocation);
    }
}
