namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// The closed structural vocabulary the generic statement parser understands:
/// which concrete operand spellings one addressing mode accepts (the notation
/// correspondence OHM-0017 deferred to the grammar tickets). Modes carry one
/// of these; the parser classifies each operand item into one and matches
/// them by equality. CPU families needing new shapes extend this enum through
/// a schema proposal instead of hiding spellings in interpreter code.
/// </summary>
public enum OperandNotationKind
{
    /// <summary>A bare register name from the pack register table (A, HL, IXH).</summary>
    Register = 0,

    /// <summary>
    /// A direct value: a numeric literal, a symbol, or an expression kept as
    /// source text (0, 00H, LABEL, LABEL+1). The session resolves non-literals.
    /// </summary>
    Immediate = 1,

    /// <summary>A parenthesized single register ((HL), (BC), (C)).</summary>
    IndirectRegister = 2,

    /// <summary>An indexed indirection ((IX+d), (IY+d), and provisionally bare (IX)/(IY)).</summary>
    IndirectIndexed = 3,

    /// <summary>A parenthesized absolute address ((1234H), (LABEL)).</summary>
    IndirectAbsolute = 4,

    /// <summary>A bare condition-code name from the pack condition table (NZ, Z, C).</summary>
    Condition = 5,
}
