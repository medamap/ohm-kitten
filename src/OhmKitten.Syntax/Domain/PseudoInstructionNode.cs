namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The grammar outcome of one common pseudo-instruction statement: its kind,
/// the exact mnemonic spelling, and its operand items in source order.
/// Meaning (address assignment, byte emission, symbol binding) belongs to
/// later stages; this node records the shared grammar only (design §2.1 R1).
/// </summary>
public sealed record PseudoInstructionNode
{
    private PseudoInstructionNode(
        PseudoInstructionKind kind,
        string mnemonic,
        IReadOnlyList<PseudoInstructionOperand> operands)
    {
        Kind = kind;
        Mnemonic = mnemonic;
        Operands = operands;
    }

    /// <summary>Which of the nine common pseudo-instructions this statement is.</summary>
    public PseudoInstructionKind Kind { get; }

    /// <summary>The mnemonic head token exactly as written; never empty.</summary>
    public string Mnemonic { get; }

    /// <summary>The operand items in source order; never null, possibly empty.</summary>
    public IReadOnlyList<PseudoInstructionOperand> Operands { get; }

    /// <summary>Returns false for a missing node; every constructed node is valid.</summary>
    public bool IsValid =>
        Mnemonic is not null
        && Mnemonic.Length != 0
        && Operands is not null;

    /// <summary>Creates one pseudo-instruction node from its already-separated parts.</summary>
    /// <param name="kind">The pseudo-instruction kind; must be defined.</param>
    /// <param name="mnemonic">The exact head token; must not be empty.</param>
    /// <param name="operands">The operand items in source order; must not be null.</param>
    public static PseudoInstructionNode FromParts(
        PseudoInstructionKind kind,
        string mnemonic,
        IReadOnlyList<PseudoInstructionOperand> operands)
    {
        if (!Enum.IsDefined(typeof(PseudoInstructionKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown pseudo-instruction kind.");
        }

        if (mnemonic is null || mnemonic.Length == 0)
        {
            throw new ArgumentException("A pseudo-instruction requires a non-empty mnemonic.", nameof(mnemonic));
        }

        ArgumentNullException.ThrowIfNull(operands);

        return new PseudoInstructionNode(kind, mnemonic, operands);
    }
}
