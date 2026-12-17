using Microsoft.Extensions.DependencyInjection;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>
/// Z80-evidenced pack fragments proving the generic statement parser. Register
/// and condition names follow design v1.0 §4.1 (A/B/C…/IXH, NZ/Z/NC/C/PO/PE/P/M),
/// addressing modes follow refinements §C (Reg8/Reg16/Imm8/Imm16/MemReg16/MemImm16/
/// MemIxDisp/BitIndex/Cond/RestartVector/PortC), and mnemonics are the ones the
/// local canon names (LD/RET/ADD/ADC/CALL/INC/PUSH/CP/XOR/OR/DEC/JR/JP) plus a few
/// structural siblings (POP/AND/RST/EX/BIT/IN/OUT/NOP) that exercise the remaining
/// shapes. Register/condition codes and encoding rules here are fixture dummies
/// with no encoding meaning; the authoritative Z80 tables arrive with the
/// instruction-table ticket and corpus backing.
/// </summary>
internal static class Z80SyntaxFixtures
{
    internal static PackStatementParserOptions Strict { get; } = new(allowLowerCaseMnemonics: false);

    internal static PackStatementParserOptions Lenient { get; } = new(allowLowerCaseMnemonics: true);

    internal static IPackStatementParser Parser()
    {
        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IPackStatementParser>();
    }

    internal static ResolvedCpuPack Z80SyntaxPack()
    {
        var pack = PackFixtures.RootPack(
            "z80-syntax-fixture",
            "z80",
            instructions: Instructions(),
            registers: Registers(),
            modes: Modes(),
            subsets: new[] { new CpuSubsetId("z80") },
            extendedNotations: ExtendedNotations());
        pack = WithConditions(pack);

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        if (!result.Success || result.Resolved is null)
        {
            var detail = result.Diagnostics.Count == 0
                ? "no diagnostics"
                : result.Diagnostics[0].Message;
            throw new InvalidOperationException(string.Concat("The syntax fixture pack must resolve: ", detail));
        }

        return result.Resolved;
    }

    internal static IReadOnlyList<RegisterDefinition> Registers() => new[]
    {
        new RegisterDefinition("A", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("B", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("C", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("D", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("E", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("H", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("L", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("I", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("R", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("IXH", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("IXL", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("IYH", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("IYL", 8, Array.Empty<string>(), 0),
        new RegisterDefinition("AF", 16, Array.Empty<string>(), 0),
        new RegisterDefinition("BC", 16, Array.Empty<string>(), 0),
        new RegisterDefinition("DE", 16, Array.Empty<string>(), 0),
        new RegisterDefinition("HL", 16, Array.Empty<string>(), 0),
        new RegisterDefinition("SP", 16, Array.Empty<string>(), 0),
        new RegisterDefinition("IX", 16, Array.Empty<string>(), 0),
        new RegisterDefinition("IY", 16, Array.Empty<string>(), 0),
        new RegisterDefinition("AF'", 16, Array.Empty<string>(), 0),
    };

    /// <summary>
    /// The pack-declared extended notations bound for this fixture. Only the
    /// '='-to-LD binding carries local evidence (a transcribed 'REG=immediate'
    /// line with OBJ-grounded LD bytes); anything else stays unbound until the
    /// instruction-table ticket with corpus backing.
    /// </summary>
    internal static IReadOnlyList<ExtendedNotationRule> ExtendedNotations() => new[]
    {
        new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals),
    };

    internal static IReadOnlyList<ConditionCodeDefinition> Conditions() => new[]
    {
        new ConditionCodeDefinition("NZ", 0),
        new ConditionCodeDefinition("Z", 0),
        new ConditionCodeDefinition("NC", 0),
        new ConditionCodeDefinition("C", 0),
        new ConditionCodeDefinition("PO", 0),
        new ConditionCodeDefinition("PE", 0),
        new ConditionCodeDefinition("P", 0),
        new ConditionCodeDefinition("M", 0),
    };

    internal static IReadOnlyList<AddressingModeDefinition> Modes() => new[]
    {
        new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
        new AddressingModeDefinition("Reg16", CpuOperandValueKind.Register, OperandNotationKind.Register),
        new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
        new AddressingModeDefinition("Imm16", CpuOperandValueKind.Address, OperandNotationKind.Immediate),
        new AddressingModeDefinition("MemReg16", CpuOperandValueKind.Address, OperandNotationKind.IndirectRegister),
        new AddressingModeDefinition("MemImm16", CpuOperandValueKind.Address, OperandNotationKind.IndirectAbsolute),
        new AddressingModeDefinition("MemIxDisp", CpuOperandValueKind.Address, OperandNotationKind.IndirectIndexed),
        new AddressingModeDefinition("BitIndex", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
        new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition),
        new AddressingModeDefinition("RestartVector", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
        new AddressingModeDefinition("PortC", CpuOperandValueKind.Address, OperandNotationKind.IndirectRegister),
    };

    internal static IReadOnlyList<InstructionDefinition> Instructions()
    {
        var definitions = new List<InstructionDefinition>
        {
            // LD in pack order: specific A-forms precede the general r-forms.
            Ld("Reg8", 8, null, "Reg8", 8, null),
            Ld("Reg8", 8, "A", "Imm8", 8, null),
            Ld("Reg8", 8, "A", "MemReg16", 16, null),
            Ld("Reg8", 8, "A", "MemIxDisp", 16, null),
            Ld("Reg8", 8, "A", "MemImm16", 16, null),
            Ld("Reg8", 8, null, "MemReg16", 16, null),
            Ld("MemReg16", 16, null, "Reg8", 8, null),
            Ld("Reg16", 16, null, "Imm16", 16, null),
            Ld("MemImm16", 16, null, "Reg16", 16, "HL"),
            Ld("Reg16", 16, "HL", "MemImm16", 16, null),
            Ld("Reg8", 8, null, "MemIxDisp", 16, null),
            Ld("MemIxDisp", 16, null, "Reg8", 8, null),
            Ld("Reg8", 8, null, "Imm8", 8, null),

            NopLike("RET"),
            Pattern("RET", PatternOf("Cond", CpuOperandValueKind.Condition, 8, null)),
            Pattern("JP", PatternOf("Imm16", CpuOperandValueKind.Address, 16, null)),
            Pattern("JP", PatternOf("Cond", CpuOperandValueKind.Condition, 8, null), PatternOf("Imm16", CpuOperandValueKind.Address, 16, null)),
            Pattern("JR", PatternOf("Imm8", CpuOperandValueKind.Integer, 8, null)),
            Pattern("JR", PatternOf("Cond", CpuOperandValueKind.Condition, 8, null), PatternOf("Imm8", CpuOperandValueKind.Integer, 8, null)),
            Pattern("CALL", PatternOf("Imm16", CpuOperandValueKind.Address, 16, null)),
            Pattern("CALL", PatternOf("Cond", CpuOperandValueKind.Condition, 8, null), PatternOf("Imm16", CpuOperandValueKind.Address, 16, null)),

            Pattern("ADD", PatternOf("Reg8", CpuOperandValueKind.Register, 8, "A"), PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("ADD", PatternOf("Reg8", CpuOperandValueKind.Register, 8, "A"), PatternOf("Imm8", CpuOperandValueKind.Integer, 8, null)),
            Pattern("ADD", PatternOf("Reg16", CpuOperandValueKind.Register, 16, "HL"), PatternOf("Reg16", CpuOperandValueKind.Register, 16, null)),
            Pattern("ADC", PatternOf("Reg8", CpuOperandValueKind.Register, 8, "A"), PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("ADC", PatternOf("Reg8", CpuOperandValueKind.Register, 8, "A"), PatternOf("Imm8", CpuOperandValueKind.Integer, 8, null)),
            Pattern("ADC", PatternOf("Reg16", CpuOperandValueKind.Register, 16, "HL"), PatternOf("Reg16", CpuOperandValueKind.Register, 16, null)),

            Pattern("INC", PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("INC", PatternOf("Reg16", CpuOperandValueKind.Register, 16, null)),
            Pattern("INC", PatternOf("MemReg16", CpuOperandValueKind.Address, 16, null)),
            Pattern("INC", PatternOf("MemIxDisp", CpuOperandValueKind.Address, 16, null)),
            Pattern("DEC", PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("DEC", PatternOf("Reg16", CpuOperandValueKind.Register, 16, null)),
            Pattern("PUSH", PatternOf("Reg16", CpuOperandValueKind.Register, 16, null)),
            Pattern("POP", PatternOf("Reg16", CpuOperandValueKind.Register, 16, null)),

            Pattern("CP", PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("CP", PatternOf("Imm8", CpuOperandValueKind.Integer, 8, null)),
            Pattern("XOR", PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("OR", PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("AND", PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("RST", PatternOf("RestartVector", CpuOperandValueKind.Integer, 8, null)),

            Pattern("EX", PatternOf("Reg16", CpuOperandValueKind.Register, 16, "DE"), PatternOf("Reg16", CpuOperandValueKind.Register, 16, "HL")),
            Pattern("EX", PatternOf("Reg16", CpuOperandValueKind.Register, 16, "AF"), PatternOf("Reg16", CpuOperandValueKind.Register, 16, "AF'")),
            Pattern("BIT", PatternOf("BitIndex", CpuOperandValueKind.Integer, 8, null), PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            Pattern("BIT", PatternOf("BitIndex", CpuOperandValueKind.Integer, 8, null), PatternOf("MemReg16", CpuOperandValueKind.Address, 16, null)),
            Pattern("IN", PatternOf("Reg8", CpuOperandValueKind.Register, 8, "A"), PatternOf("PortC", CpuOperandValueKind.Address, 8, "C")),
            Pattern("IN", PatternOf("Reg8", CpuOperandValueKind.Register, 8, "A"), PatternOf("Imm8", CpuOperandValueKind.Integer, 8, null)),
            Pattern("OUT", PatternOf("Imm8", CpuOperandValueKind.Integer, 8, null), PatternOf("Reg8", CpuOperandValueKind.Register, 8, "A")),
            Pattern("OUT", PatternOf("PortC", CpuOperandValueKind.Address, 8, "C"), PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
            NopLike("NOP"),

            // Multi-operand surfaces (structural fixtures): one statement with
            // two items parses to one two-operand node; fan-out to single
            // instructions rides E5 at encode time (instruction-table ticket).
            Pattern("PUSH", PatternOf("Reg16", CpuOperandValueKind.Register, 16, null), PatternOf("Reg16", CpuOperandValueKind.Register, 16, null)),
            Pattern("INC", PatternOf("Reg8", CpuOperandValueKind.Register, 8, null), PatternOf("Reg8", CpuOperandValueKind.Register, 8, null)),
        };
        return definitions;
    }

    private static CpuPack WithConditions(CpuPack pack) =>
        new(
            pack.PackId,
            pack.FormatVersion,
            pack.BasePackId,
            pack.OwnSubset,
            pack.AddressModel,
            pack.Registers,
            Conditions(),
            pack.Subsets,
            pack.AddressingModes,
            pack.Instructions,
            pack.StateVariables,
            pack.StateTransitions,
            pack.OptimizationRules,
            pack.BranchRules,
            pack.LoweringRules,
            pack.Diagnostics,
            pack.DialectMappings,
            pack.ExtendedNotations,
            pack.Delta,
            pack.VerificationKit);

    private static InstructionDefinition Ld(
        string firstMode,
        int firstWidth,
        string? firstFixed,
        string secondMode,
        int secondWidth,
        string? secondFixed) =>
        Pattern(
            "LD",
            PatternOf(firstMode, ValueKindOf(firstMode), firstWidth, firstFixed),
            PatternOf(secondMode, ValueKindOf(secondMode), secondWidth, secondFixed));

    private static CpuOperandValueKind ValueKindOf(string mode) =>
        ModesByName()[mode].ValueKind;

    private static Dictionary<string, AddressingModeDefinition> ModesByName()
    {
        var table = new Dictionary<string, AddressingModeDefinition>(StringComparer.Ordinal);
        var modes = Modes();
        for (var index = 0; index < modes.Count; index++)
        {
            table[modes[index].Name] = modes[index];
        }

        return table;
    }

    private static OperandPattern PatternOf(string mode, CpuOperandValueKind valueKind, int width, string? fixedRegister) =>
        new(mode, valueKind, width, fixedRegister);

    private static InstructionDefinition Pattern(string mnemonic, params OperandPattern[] operands) =>
        new(
            mnemonic,
            operands,
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    private static InstructionDefinition NopLike(string mnemonic) => Pattern(mnemonic);
}
