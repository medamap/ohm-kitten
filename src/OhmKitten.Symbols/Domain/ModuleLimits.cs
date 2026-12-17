namespace OhmKitten.Symbols.Domain;

/// <summary>
/// Module-count limits owned by the Symbols side (design §2.1 R2 keeps scope
/// rules here). The original manual caps the session at 254 modules
/// (refinements §A, OHM-CMD-002 "Too many modules!"); the 255th $BEGIN
/// carries the diagnostic instead of opening. The warning downgrade of
/// refinements §A.1 stays future Options work: the default here is the error,
/// as with the $INCLUDE nesting limit.
/// </summary>
public static class ModuleLimits
{
    /// <summary>
    /// The maximum $BEGIN count per pass. Modules opened past this count
    /// carry an OHM-CMD-002 diagnostic instead of opening.
    /// </summary>
    public const int MaxModules = 254;
}
