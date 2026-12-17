namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Per-mnemonic override for a shared table cell (e.g., footnote exclusions on specific mnemonics).
/// </summary>
public readonly record struct ClassificationMnemonicOverride(
    string Mnemonic,
    InstructionExpansionKind Classification,
    ByteSequenceStatus ByteSequenceStatus);
