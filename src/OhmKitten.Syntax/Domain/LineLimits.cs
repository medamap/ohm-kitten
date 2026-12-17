namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Line-length limits. The original manual caps one line at 128 characters
/// (refinements §A, OHM-SYN-006). Following the §A.1 revision — raise the
/// implementation limit and keep the original value as the compatibility
/// diagnostic threshold — the parser processes the full line without
/// truncation and still reports OHM-SYN-006 past the original length.
/// </summary>
public static class LineLimits
{
    /// <summary>
    /// The original-manual line length. Lines longer than this carry an
    /// OHM-SYN-006 diagnostic but are still parsed to the end of the line.
    /// </summary>
    public const int OriginalMaxLineLength = 128;
}
