namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// The closed separator vocabulary of pack-declared extended notations: which
/// single punctuation character splits a headless statement (one whose head
/// token names no mnemonic) into operand items. The generic statement parser
/// splits depth-aware on exactly this character, like it splits headed operand
/// regions on commas. New separators arrive through a schema proposal, never
/// through interpreter branches.
/// </summary>
public enum ExtendedNotationSeparator
{
    /// <summary>A headless 'left=right' statement; the pack binds which mnemonic it denotes.</summary>
    Equals = 0,

    /// <summary>A headless comma-separated statement; the pack binds which mnemonic it denotes.</summary>
    Comma = 1,
}
