using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>
/// Evidence-backed native Z80 instruction fragments proving the generic pack
/// encoder. Every byte below is grounded, never guessed: the LD/CP/JR/SCF
/// bytes come from the OBJ-backed transcription notes in
/// docs/retained_lines_v6.md (§1-1/§1-2/§1-5/§1-8), and LD A,n / RET / XOR A
/// from the worked values design v1.0 states explicitly (§0/§1.1). Each
/// evidenced pair keeps its own fixed opcode so no register-code table is
/// inferred; the full LD table and the shipped Z80 pack wait for corpus
/// backing (kk OHM-0024). Parser tables (modes, registers, conditions,
/// extended notations) are shared with <see cref="Z80SyntaxFixtures"/> so
/// parse-to-encode coherence tests run against one pack.
/// </summary>
internal static class Z80NativeFixtures
{
    internal static ResolvedCpuPack Z80NativePack()
    {
        var pack = PackFixtures.RootPack(
            "z80-native-fixture",
            "z80",
            instructions: Instructions(),
            registers: Z80SyntaxFixtures.Registers(),
            modes: Z80SyntaxFixtures.Modes(),
            subsets: new[] { new CpuSubsetId("z80") },
            optimizationRules: OptimizationRules(),
            extendedNotations: Z80SyntaxFixtures.ExtendedNotations());
        pack = WithConditions(pack);

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        if (!result.Success || result.Resolved is null)
        {
            var detail = result.Diagnostics.Count == 0
                ? "no diagnostics"
                : result.Diagnostics[0].Message;
            throw new InvalidOperationException(string.Concat("The native fixture pack must resolve: ", detail));
        }

        return result.Resolved;
    }

    internal static CpuInstructionNode Node(string mnemonic, int patternIndex, string sourceText, params CpuOperand[] operands) =>
        new(new InstructionReference(mnemonic, patternIndex), operands, sourceText);

    /// <summary>
    /// Test-side stand-in for session resolution: registers and conditions map
    /// to code zero (the fixed-opcode native rules never read them), literals
    /// keep their value and notation. Symbols and expressions need the real
    /// session and stay out of reach here.
    /// </summary>
    internal static CpuResolvedOperands Resolve(CpuInstructionNode node)
    {
        var resolved = new CpuResolvedOperand[node.Operands.Count];
        for (var index = 0; index < node.Operands.Count; index++)
        {
            var operand = node.Operands[index];
            switch (operand.Kind)
            {
                case CpuOperandKind.Register:
                    resolved[index] = CpuResolvedOperand.RegisterCode(0);
                    break;
                case CpuOperandKind.Literal:
                    resolved[index] = CpuResolvedOperand.Integer(operand.Literal!.Value, operand.Literal);
                    break;
                case CpuOperandKind.Condition:
                    resolved[index] = CpuResolvedOperand.ConditionCode(0);
                    break;
                default:
                    throw new InvalidOperationException(string.Concat(
                        "The fixture resolves registers, literals, and conditions only: ", operand.Kind.ToString(), "."));
            }
        }

        return new CpuResolvedOperands(resolved);
    }

    /// <summary>
    /// The evidenced E6 row (kk OHM-0022): design v1.0 §0/§1.1/§5.4 and
    /// refinements §C state that `LD A,0` becomes XOR A (AFh) while
    /// `LD A,00H` stays LD A,00H (3Eh 00h), firing exactly when the literal
    /// spells decimal zero. The trigger names the LD A,n pattern ("LD", 3)
    /// so sibling LD patterns (LD A,C, LD BC,nn, …) never rewrite; the
    /// condition pins the radix only, so decimal `00` fires too (the canon
    /// letter "10進の 0"; the corpus will confirm the digit sensitivity).
    /// CP A,0 to OR A, CP r,0 to INC/DEC, and the "etc." rows stay out: their
    /// trigger shapes and outputs carry no repo evidence (OHM-0022 report).
    /// </summary>
    internal static IReadOnlyList<NotationOptimizationRule> OptimizationRules() => new[]
    {
        new NotationOptimizationRule(
            "LdA0ToXorA",
            new InstructionReference("LD", 3),
            1,
            0,
            new LiteralNotationCondition(10, null, null, null, null),
            new InstructionReference("XOR", 0)),
    };

    internal static IReadOnlyList<InstructionDefinition> Instructions() => new[]
    {
        // OBJ §1-2 ($451A): LD A,C / CP 07h / JR Z / SCF.
        LdRegReg("A", "C", 0x79, EvidenceConfidence.Corroborated),
        // OBJ §1-8 ($6446): LD A,H / CP 78h and LD A,L / CP 00h.
        LdRegReg("A", "H", 0x7C, EvidenceConfidence.Corroborated),
        LdRegReg("A", "L", 0x7D, EvidenceConfidence.Corroborated),
        // Design v1.0 §0/§1.1: LD A,00H is 3Eh 00h.
        LdRegImm("A", "Imm8", 0x3E, EvidenceConfidence.Documented),
        // OBJ §1-1 ($3F88): LD BC,0DD04h is 01h 04h DDh (little-endian).
        LdRegImm16("BC", 0x01, EvidenceConfidence.Corroborated),
        // OBJ §1-5 ($4E8B): LD DE,4EFBh is 11h FBh 4Eh (little-endian).
        LdRegImm16("DE", 0x11, EvidenceConfidence.Corroborated),
        // OBJ §1-2/§1-8: CP 07h, CP 78h, CP 00h are FEh n.
        CpImm(0xFE, EvidenceConfidence.Corroborated),
        // OBJ §1-1/§1-8: JR NZ,e is 20h e.
        JrCond("NZ", 0x20, EvidenceConfidence.Corroborated),
        // OBJ §1-2: JR Z,e is 28h e.
        JrCond("Z", 0x28, EvidenceConfidence.Corroborated),
        // OBJ §1-5: JR NC,e is 30h e.
        JrCond("NC", 0x30, EvidenceConfidence.Corroborated),
        // OBJ §1-2 ($451A): SCF is 37h.
        NopLike("SCF", 0x37, EvidenceConfidence.Corroborated),
        // Design v1.0 §1.1: the LD A,0 / RET pipeline emits AFh C9h.
        NopLike("RET", 0xC9, EvidenceConfidence.Documented),
        // Design v1.0 §0: LD A,0 becomes XOR A (AFh).
        XorA(0xAF, EvidenceConfidence.Documented),
    };

    private static CpuPack WithConditions(CpuPack pack) =>
        new(
            pack.PackId,
            pack.FormatVersion,
            pack.BasePackId,
            pack.OwnSubset,
            pack.AddressModel,
            pack.Registers,
            Z80SyntaxFixtures.Conditions(),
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

    private static InstructionDefinition LdRegReg(string destination, string source, byte opcode, EvidenceConfidence confidence) =>
        new(
            "LD",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, destination),
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, source),
            },
            new EncodingRule(new[]
            {
                ByteWord("opcode", FieldValueSource.Fixed(opcode)),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            confidence,
            null);

    private static InstructionDefinition LdRegImm(string destination, string immediateMode, byte opcode, EvidenceConfidence confidence) =>
        new(
            "LD",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, destination),
                new OperandPattern(immediateMode, CpuOperandValueKind.Integer, 8, null),
            },
            new EncodingRule(new[]
            {
                ByteWord("opcode", FieldValueSource.Fixed(opcode)),
                ByteWord("n", FieldValueSource.FromOperand(1)),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            confidence,
            null);

    private static InstructionDefinition LdRegImm16(string destination, byte opcode, EvidenceConfidence confidence) =>
        new(
            "LD",
            new[]
            {
                new OperandPattern("Reg16", CpuOperandValueKind.Register, 16, destination),
                new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null),
            },
            new EncodingRule(new[]
            {
                ByteWord("opcode", FieldValueSource.Fixed(opcode)),
                new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(1)) }, null),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            confidence,
            null);

    private static InstructionDefinition CpImm(byte opcode, EvidenceConfidence confidence) =>
        new(
            "CP",
            new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null) },
            new EncodingRule(new[]
            {
                ByteWord("opcode", FieldValueSource.Fixed(opcode)),
                ByteWord("n", FieldValueSource.FromOperand(0)),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            confidence,
            null);

    private static InstructionDefinition JrCond(string condition, byte opcode, EvidenceConfidence confidence) =>
        new(
            "JR",
            new[]
            {
                new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, condition),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
            },
            new EncodingRule(new[]
            {
                ByteWord("opcode", FieldValueSource.Fixed(opcode)),
                ByteWord("e", FieldValueSource.FromOperand(1)),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            confidence,
            null);

    private static InstructionDefinition XorA(byte opcode, EvidenceConfidence confidence) =>
        new(
            "XOR",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A") },
            new EncodingRule(new[]
            {
                ByteWord("opcode", FieldValueSource.Fixed(opcode)),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            confidence,
            null);

    private static InstructionDefinition NopLike(string mnemonic, byte opcode, EvidenceConfidence confidence) =>
        new(
            mnemonic,
            Array.Empty<OperandPattern>(),
            new EncodingRule(new[]
            {
                ByteWord("opcode", FieldValueSource.Fixed(opcode)),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            confidence,
            null);

    private static EncodingWord ByteWord(string name, FieldValueSource source) =>
        new(8, new[] { new EncodingField(name, 8, 0, source) }, null);
}
