namespace OhmKitten.Symbols.Domain;

/// <summary>
/// One symbol spelling read through the provisional scope rules (design §2.1
/// R2: identity and scope judgments belong to Symbols). The canonical
/// documents attest the spellings ($BEGIN/$END modules, PUBLIC with ::,
/// EXTRN, the $$ escape) but fix no complete grammar, so this table isolates
/// one reading: a leading "$$" escapes to the global scope, a single "::" run
/// with non-empty text on both sides qualifies (module::name), and anything
/// else stays plain (module-relative when a module is open, global otherwise).
/// Storage keys come from <see cref="ToStorageKey"/>; only this file changes
/// when the original-manual wording settles the open points.
/// </summary>
public readonly struct ScopedName : IEquatable<ScopedName>
{
    private readonly string? _writtenText;
    private readonly string? _qualifier;
    private readonly string? _baseName;

    private ScopedName(string writtenText, string? qualifier, string baseName, bool isGlobalEscape)
    {
        _writtenText = writtenText;
        _qualifier = qualifier;
        _baseName = baseName;
        IsGlobalEscape = isGlobalEscape;
    }

    /// <summary>The symbol text exactly as written; never empty.</summary>
    public string WrittenText => _writtenText ?? string.Empty;

    /// <summary>The qualifier of a qualified name; null unless <see cref="IsQualified"/>.</summary>
    public string? Qualifier => _qualifier;

    /// <summary>The base name: the escape target, the qualified tail, or the whole text.</summary>
    public string BaseName => _baseName ?? string.Empty;

    /// <summary>True for a "$$"-led escape to the global scope.</summary>
    public bool IsGlobalEscape { get; }

    /// <summary>True for a single-run "qualifier::base" spelling.</summary>
    public bool IsQualified => _qualifier is not null;

    /// <summary>True for a plain, module-relative-or-global spelling.</summary>
    public bool IsPlain => !IsGlobalEscape && !IsQualified;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_writtenText)
        && !string.IsNullOrWhiteSpace(_baseName)
        && (_qualifier is null || _qualifier.Length != 0);

    /// <summary>Parses one symbol text into its provisional scope reading.</summary>
    /// <param name="text">The exact symbol text; never null or blank.</param>
    /// <returns>The parsed scope reading; always valid.</returns>
    public static ScopedName Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("A symbol name must not be blank.", nameof(text));
        }

        if (text.Length > 2 && text[0] == '$' && text[1] == '$')
        {
            return new ScopedName(text, null, text.Substring(2), true);
        }

        if (TrySplitQualifier(text, out var qualifier, out var baseName))
        {
            return new ScopedName(text, qualifier, baseName, false);
        }

        return new ScopedName(text, null, text, false);
    }

    /// <summary>
    /// Computes the flat storage key for this spelling under the current
    /// module: a qualified name keeps its written text, an escape keeps its
    /// base, and a plain name joins the module qualifier with "::" (or keeps
    /// its text outside any module). The caller resolves anonymous modules to
    /// a qualifier before calling; a blank qualifier is rejected.
    /// </summary>
    /// <param name="currentModuleQualifier">The open module qualifier, or null outside any module.</param>
    /// <returns>The storage key; never empty.</returns>
    public string ToStorageKey(string? currentModuleQualifier)
    {
        if (currentModuleQualifier is not null && string.IsNullOrWhiteSpace(currentModuleQualifier))
        {
            throw new ArgumentException("A module qualifier must not be blank; pass null outside any module.", nameof(currentModuleQualifier));
        }

        if (IsQualified)
        {
            return WrittenText;
        }

        if (IsGlobalEscape)
        {
            return BaseName;
        }

        if (currentModuleQualifier is null)
        {
            return WrittenText;
        }

        return string.Concat(currentModuleQualifier, "::", BaseName);
    }

    public bool Equals(ScopedName other) =>
        string.Equals(_writtenText, other._writtenText, StringComparison.Ordinal)
        && string.Equals(_qualifier, other._qualifier, StringComparison.Ordinal)
        && string.Equals(_baseName, other._baseName, StringComparison.Ordinal)
        && IsGlobalEscape == other.IsGlobalEscape;

    public override bool Equals(object? obj) => obj is ScopedName other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_writtenText, _qualifier, _baseName, IsGlobalEscape);

    public static bool operator ==(ScopedName left, ScopedName right) => left.Equals(right);

    public static bool operator !=(ScopedName left, ScopedName right) => !left.Equals(right);

    private static bool TrySplitQualifier(string text, out string qualifier, out string baseName)
    {
        qualifier = string.Empty;
        baseName = string.Empty;

        var runStart = -1;
        var runCount = 0;
        var runPosition = -1;
        var runLength = 0;
        for (var index = 0; index <= text.Length; index++)
        {
            var isColon = index < text.Length && text[index] == ':';
            if (isColon && runStart < 0)
            {
                runStart = index;
            }

            if (!isColon && runStart >= 0)
            {
                runCount++;
                runPosition = runStart;
                runLength = index - runStart;
                runStart = -1;
            }
        }

        if (runCount != 1 || runLength != 2 || runPosition == 0 || runPosition + runLength == text.Length)
        {
            return false;
        }

        qualifier = text.Substring(0, runPosition);
        baseName = text.Substring(runPosition + runLength);
        return true;
    }
}
