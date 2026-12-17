namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The grammar outcome of one PUBLIC/EXTRN directive statement: its kind, the
/// exact head spelling, and its declared names in source order (each trimmed,
/// non-blank). Meaning (export/import sets, cross-module matching) belongs to
/// Symbols and the Linker; this node records the shared grammar only
/// (design §2.1 R1).
/// </summary>
public sealed record ScopeDirectiveNode
{
    private ScopeDirectiveNode(
        ScopeDirectiveKind kind,
        string headSpelling,
        IReadOnlyList<string> names)
    {
        Kind = kind;
        HeadSpelling = headSpelling;
        Names = names;
    }

    /// <summary>Which of the two linkage directives this statement is.</summary>
    public ScopeDirectiveKind Kind { get; }

    /// <summary>The head token exactly as written; never empty.</summary>
    public string HeadSpelling { get; }

    /// <summary>The declared names in source order; never null, possibly empty.</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>Returns false for a missing node; every constructed node is valid.</summary>
    public bool IsValid =>
        HeadSpelling is not null
        && HeadSpelling.Length != 0
        && Names is not null;

    /// <summary>Creates one scope-directive node from its already-separated parts.</summary>
    /// <param name="kind">The directive kind; must be defined.</param>
    /// <param name="headSpelling">The exact head token; must not be empty.</param>
    /// <param name="names">The declared names in source order; must not be null.</param>
    public static ScopeDirectiveNode FromParts(
        ScopeDirectiveKind kind,
        string headSpelling,
        IReadOnlyList<string> names)
    {
        if (!Enum.IsDefined(typeof(ScopeDirectiveKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown scope-directive kind.");
        }

        if (headSpelling is null || headSpelling.Length == 0)
        {
            throw new ArgumentException("A scope directive requires a non-empty head spelling.", nameof(headSpelling));
        }

        ArgumentNullException.ThrowIfNull(names);

        return new ScopeDirectiveNode(kind, headSpelling, names);
    }
}
