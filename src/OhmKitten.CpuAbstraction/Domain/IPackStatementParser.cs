namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Pack-driven statement parsing: the reinterpretation of design v1.0 §4.1
/// ICpuStatementParser. Parses one statement's source text (mnemonic plus
/// operands, without label or comment) into a CPU instruction node using the
/// resolved pack's tables. Pure, deterministic, and IO-free; symbol and
/// expression resolution belong to the session, not here.
/// </summary>
public interface IPackStatementParser
{
    /// <param name="statementText">One statement's source text; never null.</param>
    /// <param name="pack">The resolved pack whose tables drive parsing; never null.</param>
    /// <param name="state">The current assembler state; never null.</param>
    /// <param name="options">The effective per-parse switch values; the session supplies them.</param>
    PackStatementParseResult ParseStatement(
        string statementText,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        PackStatementParserOptions options);
}
