using System.Globalization;
using OhmKitten.Common.Domain;

namespace OhmKitten.Symbols.Domain;

/// <summary>
/// The identity of one macro-local label occurrence: (definition id,
/// expansion id, local name). Every expansion occurrence takes a fresh
/// expansion id, so the same "?1" written once in a body maps to distinct
/// storage keys per call and per repeat iteration — repeated expansion can
/// never multiply-define by construction (design §2.2: identity and scope
/// judgments belong to Symbols). The session resolves a rewritten "..n"
/// spelling on an expanded line to this key through the innermost
/// provenance frame; the text rule itself is <see cref="MacroLocalSyntax"/>.
/// </summary>
public readonly struct MacroLocalKey : IEquatable<MacroLocalKey>
{
    private readonly string? _localName;

    /// <summary>Creates one macro-local identity.</summary>
    /// <param name="definitionId">The expanded definition; must be valid.</param>
    /// <param name="expansionId">The expansion occurrence; must be valid.</param>
    /// <param name="localName">The local name as written ("?n"); never blank.</param>
    public MacroLocalKey(MacroDefinitionId definitionId, ExpansionId expansionId, string localName)
    {
        if (!definitionId.IsValid)
        {
            throw new ArgumentException("A macro-local key requires a valid definition identifier.", nameof(definitionId));
        }

        if (!expansionId.IsValid)
        {
            throw new ArgumentException("A macro-local key requires a valid expansion identifier.", nameof(expansionId));
        }

        ArgumentNullException.ThrowIfNull(localName);

        if (string.IsNullOrWhiteSpace(localName))
        {
            throw new ArgumentException("A macro-local key requires a non-blank local name.", nameof(localName));
        }

        DefinitionId = definitionId;
        ExpansionId = expansionId;
        _localName = localName;
    }

    /// <summary>The expanded definition (named macro or anonymous repeat block).</summary>
    public MacroDefinitionId DefinitionId { get; }

    /// <summary>The expansion occurrence that owns this label instance.</summary>
    public ExpansionId ExpansionId { get; }

    /// <summary>The local name exactly as written ("?n"); never blank.</summary>
    public string LocalName => _localName ?? string.Empty;

    public bool IsValid =>
        DefinitionId.IsValid
        && ExpansionId.IsValid
        && !string.IsNullOrWhiteSpace(_localName);

    /// <summary>
    /// Computes the flat storage key for the symbol table. Control-character
    /// separators keep macro-local keys disjoint from every spelling-derived
    /// key (plain, qualified, or escaped names hold source text only), so a
    /// rewritten "..1" can never collide with a literal "..1" defined outside
    /// any expansion.
    /// </summary>
    /// <returns>The storage key; never empty.</returns>
    public string ToStorageKey() => string.Concat(
        "\u0001macro\u0001",
        DefinitionId.Value.ToString(CultureInfo.InvariantCulture),
        "\u0001",
        ExpansionId.Value.ToString(CultureInfo.InvariantCulture),
        "\u0001",
        LocalName);

    public bool Equals(MacroLocalKey other) =>
        DefinitionId.Equals(other.DefinitionId)
        && ExpansionId.Equals(other.ExpansionId)
        && string.Equals(_localName, other._localName, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is MacroLocalKey other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(DefinitionId, ExpansionId, _localName);

    public static bool operator ==(MacroLocalKey left, MacroLocalKey right) => left.Equals(right);

    public static bool operator !=(MacroLocalKey left, MacroLocalKey right) => !left.Equals(right);
}
