namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Expansion classification of an instruction cell in a CPU appendix table
/// (design_refinements_v0.2.md §C). CPU-agnostic value vocabulary.
/// </summary>
public enum InstructionExpansionKind
{
    /// <summary>CPU native single instruction (legend: ■).</summary>
    Native = 0,

    /// <summary>Synthesized without clobbering other registers (legend: ●).</summary>
    Clean = 1,

    /// <summary>Synthesized affecting flags only (legend: ○).</summary>
    FlagOnly = 2,

    /// <summary>Synthesized affecting the primary accumulator register only (legend: A).</summary>
    ViaA = 3,

    /// <summary>Synthesized using the stack while preserving other registers (legend: SP).</summary>
    ViaStack = 4,

    /// <summary>Explicitly unsupported / empty cell or excluded by table footnote.</summary>
    Unsupported = 5,

    /// <summary>Could not be conclusively determined from the source table (never guessed).</summary>
    Undetermined = 6,
}
