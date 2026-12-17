namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Macro capacity limits behind OHM-MAC-002 (refinements §A). The original
/// manual attests the ﾏｸﾛTBL/ﾏｸﾛﾜｰｸ overflows without fixing sizes for a
/// reimplementation, so every value here is provisional: named definitions
/// map to the table message, bodies/iterations/nesting/output map to the
/// work message. The §A.1 warning downgrade stays future Options work: the
/// default here is the error, as with the module and $INCLUDE limits.
/// </summary>
public static class MacroLimits
{
    /// <summary>
    /// The maximum distinct macro names per expansion run. Defining past
    /// this count carries an OHM-MAC-002 ﾏｸﾛTBL diagnostic instead of
    /// registering; redefinition of a known name takes no new slot.
    /// </summary>
    public const int MaxMacroDefinitions = 256;

    /// <summary>
    /// The maximum body lines per macro definition. Longer bodies carry an
    /// OHM-MAC-002 ﾏｸﾛﾜｰｸ diagnostic instead of registering.
    /// </summary>
    public const int MaxMacroBodyLines = 1024;

    /// <summary>
    /// The maximum REPT iteration count. Larger counts carry an OHM-MAC-002
    /// ﾏｸﾛﾜｰｸ diagnostic instead of expanding.
    /// </summary>
    public const int MaxReptIterations = 256;

    /// <summary>
    /// The layer-2 runaway guard: the maximum macro/repeat nesting depth
    /// during expansion. Calls past this depth carry an OHM-MAC-002
    /// ﾏｸﾛﾜｰｸ diagnostic instead of expanding. Identical-state recursion
    /// is caught earlier by the layer-1 cycle guard (OHM-MAC-003), so this
    /// backstop only fires for ever-changing recursion; the value is raised
    /// far above the original 16 (provisional: 256, see the OHM-0014 report
    /// for the rationale).
    /// </summary>
    public const int MaxExpansionNesting = 256;

    /// <summary>
    /// The maximum emitted lines per expansion run. Reaching this count
    /// carries an OHM-MAC-002 ﾏｸﾛﾜｰｸ diagnostic and aborts the run.
    /// </summary>
    public const int MaxExpandedLines = 65536;
}
