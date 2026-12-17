namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Per-parse switch values owned by the caller. This mirrors the C switch
/// (AssembleOptions.ColonAsDataSeparator) and the string-literal encoding
/// (AssembleOptions.StringLiteralEncoding) as plain values so the Syntax
/// assembly never references the Options assembly; the session maps the
/// effective values into this struct before parsing each statement.
/// </summary>
public readonly struct PseudoInstructionParserOptions : IEquatable<PseudoInstructionParserOptions>
{
    /// <summary>
    /// The mandated default string-literal code page: Shift-JIS (design §5.3, Q4).
    /// The struct itself fixes no C-switch default; the caller always supplies both values.
    /// </summary>
    public const int DefaultStringLiteralCodePage = 932;

    /// <summary>Creates parser options with explicit switch values.</summary>
    /// <param name="colonAsDataSeparator">
    /// True when a lone colon also separates DB/DM/DW operand items.
    /// </param>
    /// <param name="stringLiteralCodePage">
    /// The effective string-literal encoding code page; must be positive.
    /// </param>
    public PseudoInstructionParserOptions(bool colonAsDataSeparator, int stringLiteralCodePage)
    {
        if (stringLiteralCodePage <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stringLiteralCodePage),
                "A string-literal code page must be positive.");
        }

        ColonAsDataSeparator = colonAsDataSeparator;
        StringLiteralCodePage = stringLiteralCodePage;
    }

    /// <summary>Whether a lone colon separates DB/DM/DW operand items.</summary>
    public bool ColonAsDataSeparator { get; }

    /// <summary>The effective string-literal encoding code page.</summary>
    public int StringLiteralCodePage { get; }

    /// <summary>Returns false for the default struct value, which carries no code page.</summary>
    public bool IsValid => StringLiteralCodePage > 0;

    public bool Equals(PseudoInstructionParserOptions other) =>
        ColonAsDataSeparator == other.ColonAsDataSeparator
        && StringLiteralCodePage == other.StringLiteralCodePage;

    public override bool Equals(object? obj) => obj is PseudoInstructionParserOptions other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(ColonAsDataSeparator, StringLiteralCodePage);

    public static bool operator ==(PseudoInstructionParserOptions left, PseudoInstructionParserOptions right) =>
        left.Equals(right);

    public static bool operator !=(PseudoInstructionParserOptions left, PseudoInstructionParserOptions right) =>
        !left.Equals(right);
}
