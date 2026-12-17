namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Per-parse switch values owned by the caller. This mirrors the K switch
/// (AssembleOptions.AllowLowerCaseMnemonics) as a plain value so the
/// CpuAbstraction assembly never references the Options assembly; the session
/// maps the effective switch value into this struct before parsing each
/// statement. The struct itself fixes no K default; the caller always supplies
/// the value explicitly.
/// </summary>
public readonly struct PackStatementParserOptions : IEquatable<PackStatementParserOptions>
{
    private readonly bool _disallowExtendedSyntax;

    /// <summary>Creates parser options with an explicit lowercase choice.</summary>
    /// <param name="allowLowerCaseMnemonics">
    /// True when lowercase ASCII in mnemonics, registers, conditions, and
    /// dialect spellings is accepted; false requires the exact canonical
    /// (pack-defined, uppercase) spelling.
    /// </param>
    /// <param name="allowExtendedSyntax">
    /// True (default) to allow pack-declared extended notations (e.g. assignment form),
    /// multi-operand mnemonics, and chained three-operand shorthands; false to accept
    /// only standard mnemonic syntax.
    /// </param>
    public PackStatementParserOptions(bool allowLowerCaseMnemonics, bool allowExtendedSyntax = true)
    {
        AllowLowerCaseMnemonics = allowLowerCaseMnemonics;
        _disallowExtendedSyntax = !allowExtendedSyntax;
    }

    /// <summary>Whether lowercase ASCII spellings are accepted (the K switch).</summary>
    public bool AllowLowerCaseMnemonics { get; }

    /// <summary>Whether pack-declared extended syntax shorthands are accepted.</summary>
    public bool AllowExtendedSyntax => !_disallowExtendedSyntax;

    public bool Equals(PackStatementParserOptions other) =>
        AllowLowerCaseMnemonics == other.AllowLowerCaseMnemonics
        && _disallowExtendedSyntax == other._disallowExtendedSyntax;

    public override bool Equals(object? obj) => obj is PackStatementParserOptions other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(AllowLowerCaseMnemonics, _disallowExtendedSyntax);

    public static bool operator ==(PackStatementParserOptions left, PackStatementParserOptions right) =>
        left.Equals(right);

    public static bool operator !=(PackStatementParserOptions left, PackStatementParserOptions right) =>
        !left.Equals(right);
}
