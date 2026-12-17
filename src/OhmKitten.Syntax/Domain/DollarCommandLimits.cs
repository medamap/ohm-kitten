namespace OhmKitten.Syntax.Domain;

/// <summary>
/// $-command resolution limits owned by the Syntax side (design §7.2 keeps
/// these rules out of Symbols). The original manual caps $INCLUDE nesting at
/// 4 levels (refinements §A, OHM-CMD-001); the entry source counts as depth
/// zero, so an $INCLUDE at depth four is already over the limit.
/// </summary>
public static class DollarCommandLimits
{
    /// <summary>
    /// The maximum $INCLUDE nesting depth. Sources included past this depth
    /// carry an OHM-CMD-001 diagnostic instead of resolving.
    /// </summary>
    public const int MaxIncludeNesting = 4;
}
