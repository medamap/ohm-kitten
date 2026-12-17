namespace OhmKitten.Common.Domain;

/// <summary>
/// One expansion step inside a <see cref="LineProvenance"/> chain: the call
/// site and the definition (body-line) site travel together, so a diagnostic
/// can show both the caller side and the definition side. Macro frames carry
/// the macro name; repeat frames carry an empty name and
/// <see cref="ExpansionKind.Repeat"/>.
/// </summary>
public sealed record ExpansionFrame
{
    private ExpansionFrame(
        ExpansionKind kind,
        ExpansionId expansionId,
        MacroDefinitionId definitionId,
        string name,
        SourceLocation callLocation,
        SourceLocation definitionLocation)
    {
        Kind = kind;
        ExpansionId = expansionId;
        DefinitionId = definitionId;
        Name = name;
        CallLocation = callLocation;
        DefinitionLocation = definitionLocation;
    }

    /// <summary>Whether this frame is a macro expansion or a repeat iteration.</summary>
    public ExpansionKind Kind { get; }

    /// <summary>The occurrence identifier; fresh for every expansion and iteration.</summary>
    public ExpansionId ExpansionId { get; }

    /// <summary>The expanded definition (named macro or anonymous repeat block).</summary>
    public MacroDefinitionId DefinitionId { get; }

    /// <summary>The macro name exactly as defined; empty for repeat frames.</summary>
    public string Name { get; }

    /// <summary>Where the expansion was invoked (call line or REPT line).</summary>
    public SourceLocation CallLocation { get; }

    /// <summary>Where the expanded text was written (the body line).</summary>
    public SourceLocation DefinitionLocation { get; }

    /// <summary>Returns false for a missing frame; every constructed frame is valid.</summary>
    public bool IsValid =>
        Name is not null
        && ExpansionId.IsValid
        && DefinitionId.IsValid
        && CallLocation.IsValid
        && DefinitionLocation.IsValid
        && (Kind != ExpansionKind.Macro || Name.Length != 0)
        && (Kind != ExpansionKind.Repeat || Name.Length == 0);

    /// <summary>Creates one expansion frame from its already-separated parts.</summary>
    /// <param name="kind">The scope kind; must be defined.</param>
    /// <param name="expansionId">The occurrence identifier; must be valid.</param>
    /// <param name="definitionId">The definition identifier; must be valid.</param>
    /// <param name="name">The macro name; non-empty for macros, empty for repeats.</param>
    /// <param name="callLocation">The invocation position; must be valid.</param>
    /// <param name="definitionLocation">The body-line position; must be valid.</param>
    public static ExpansionFrame FromParts(
        ExpansionKind kind,
        ExpansionId expansionId,
        MacroDefinitionId definitionId,
        string name,
        SourceLocation callLocation,
        SourceLocation definitionLocation)
    {
        if (!Enum.IsDefined(typeof(ExpansionKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown expansion kind.");
        }

        if (!expansionId.IsValid)
        {
            throw new ArgumentException("An expansion frame requires a valid expansion identifier.", nameof(expansionId));
        }

        if (!definitionId.IsValid)
        {
            throw new ArgumentException("An expansion frame requires a valid definition identifier.", nameof(definitionId));
        }

        ArgumentNullException.ThrowIfNull(name);

        if (kind == ExpansionKind.Macro && name.Length == 0)
        {
            throw new ArgumentException("A macro frame requires a non-empty macro name.", nameof(name));
        }

        if (kind == ExpansionKind.Repeat && name.Length != 0)
        {
            throw new ArgumentException("A repeat frame carries no macro name.", nameof(name));
        }

        if (!callLocation.IsValid)
        {
            throw new ArgumentException("An expansion frame requires a valid call location.", nameof(callLocation));
        }

        if (!definitionLocation.IsValid)
        {
            throw new ArgumentException("An expansion frame requires a valid definition location.", nameof(definitionLocation));
        }

        return new ExpansionFrame(kind, expansionId, definitionId, name, callLocation, definitionLocation);
    }
}
