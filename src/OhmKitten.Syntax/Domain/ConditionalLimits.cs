namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Conditional-assembly nesting limits behind OHM-CND-001 (refinements §A).
/// The catalog caps $IF nesting at 8 levels, while the §A.1 revision raises
/// the implementation limit to 128 and keeps the original 8 as the
/// compatibility diagnostic threshold (a warning by default, an error only in
/// strict original-compatibility mode). Diagnostics carry no severity yet and
/// no compatibility-mode option exists, so the raised limit is enforced as the
/// error and the downgrade stays future Options work, as with the module and
/// $INCLUDE limits. Both values are isolated here so the tension stays visible.
/// </summary>
public static class ConditionalLimits
{
    /// <summary>
    /// The maximum $IF/$IF1/$IF2 nesting depth. Opening past this depth
    /// carries an OHM-CND-001 $IF nesting overflow! diagnostic and the broken
    /// block is skipped; the original manual caps this at 8 (see
    /// <see cref="OriginalMaxIfNesting"/>).
    /// </summary>
    public const int MaxIfNesting = 128;

    /// <summary>
    /// The original-manual $IF nesting depth, kept as the compatibility
    /// diagnostic threshold for the future §A.1 downgrade mechanism. Crossing
    /// it will warn by default and fail only in strict mode; enforcement is
    /// deferred until Options carries that mode.
    /// </summary>
    public const int OriginalMaxIfNesting = 8;
}
