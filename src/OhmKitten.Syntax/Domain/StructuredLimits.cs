namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Structured-statement nesting limits behind OHM-STR-003 (refinements §A).
/// The catalog caps structured nesting at 16 levels, while the §A.1 revision
/// raises the implementation limit to 256 and keeps the original 16 as the
/// compatibility diagnostic threshold (a warning by default, an error only in
/// strict original-compatibility mode). Diagnostics carry no severity yet and
/// no compatibility-mode option exists, so the raised limit is enforced as the
/// error and the downgrade stays future Options work, as with the $IF and
/// module limits. Both values are isolated here so the tension stays visible.
/// </summary>
public static class StructuredLimits
{
    /// <summary>
    /// The maximum structured-block nesting depth. Opening past this depth
    /// carries an OHM-STR-003 Struct stack overflow! diagnostic; the original
    /// manual caps this at 16 (see <see cref="OriginalMaxStructureNesting"/>).
    /// </summary>
    public const int MaxStructureNesting = 256;

    /// <summary>
    /// The original-manual structured nesting depth, kept as the compatibility
    /// diagnostic threshold for the future §A.1 downgrade mechanism. Crossing
    /// it will warn by default and fail only in strict mode; enforcement is
    /// deferred until Options carries that mode.
    /// </summary>
    public const int OriginalMaxStructureNesting = 16;
}
