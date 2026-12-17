using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackStatementParserPatternTests
{
    [Fact]
    public void RegisterWidthSelectsThePattern()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var narrow = parser.ParseStatement("LD A,HL", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(narrow.Success);
        Assert.Equal("OHM-SYN-001", narrow.Diagnostics[0].Code.Value);
        Assert.Equal("Syntax error: no operand pattern of 'LD' matches 2 operands.", narrow.Diagnostics[0].Message);

        var wide = parser.ParseStatement("LD BC,nn", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(wide.Success);
        Assert.Equal(new InstructionReference("LD", 7), wide.Node!.Reference);
    }

    [Fact]
    public void RegistersNeverSatisfyImmediatePositions()
    {
        // LD HL,BC must not read as (16-bit, immediate): registers are
        // reserved words in operand position, never immediate values.
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD HL,BC", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: no operand pattern of 'LD' matches 2 operands.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void PureRegisterFailuresUseTheIllegalRegisterCode()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var push = parser.ParseStatement("PUSH X", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(push.Success);
        Assert.Equal("OHM-GEN-005", push.Diagnostics[0].Code.Value);
        Assert.Equal("Illegal register: 'X' is not a register.", push.Diagnostics[0].Message);

        var load = parser.ParseStatement("LD FOO,BAR", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(load.Success);
        Assert.Equal("OHM-GEN-005", load.Diagnostics[0].Code.Value);
        Assert.Equal("Illegal register: 'FOO' is not a register.", load.Diagnostics[0].Message);

        var badDestWithImm = parser.ParseStatement("LD Q,0", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(badDestWithImm.Success);
        Assert.Equal("OHM-GEN-005", badDestWithImm.Diagnostics[0].Code.Value);
        Assert.Equal("Illegal register: 'Q' is not a register.", badDestWithImm.Diagnostics[0].Message);
    }

    [Fact]
    public void ImmediateOperandOnRegisterOnlyInstructionReportsPatternMismatchNotIllegalRegister()
    {
        // A pack where XOR only has register form (no XOR n immediate form):
        // "XOR 1" must report pattern mismatch (OHM-SYN-001), not OHM-GEN-005 "'1' is not a register".
        var xorOnlyRegPack = PackFixtures.RootPack(
            "xor-reg-only",
            "xor-subset",
            instructions: new[]
            {
                new InstructionDefinition(
                    "XOR",
                    new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
                    PackFixtures.SingleByteRule(0xA8),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            registers: Z80SyntaxFixtures.Registers(),
            modes: Z80SyntaxFixtures.Modes());
        var loaded = PackFixtures.Loader().Resolve(xorOnlyRegPack, Array.Empty<CpuPack>());
        Assert.True(loaded.Success);
        var parser = Z80SyntaxFixtures.Parser();

        var xorImm = parser.ParseStatement("XOR 1", loaded.Resolved!, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(xorImm.Success);
        var xorImmDiag = Assert.Single(xorImm.Diagnostics);
        Assert.Equal("OHM-SYN-001", xorImmDiag.Code.Value);
        Assert.Equal("Syntax error: no operand pattern of 'XOR' matches 1 operand.", xorImmDiag.Message);

        var xorExpr = parser.ParseStatement("XOR 1+2", loaded.Resolved!, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(xorExpr.Success);
        var xorExprDiag = Assert.Single(xorExpr.Diagnostics);
        Assert.Equal("OHM-SYN-001", xorExprDiag.Code.Value);
        Assert.Equal("Syntax error: no operand pattern of 'XOR' matches 1 operand.", xorExprDiag.Message);

        // Against the standard syntax fixture pack, PUSH 123 also reports pattern mismatch, not Illegal register.
        var pushImm = parser.ParseStatement("PUSH 123", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(pushImm.Success);
        var pushImmDiag = Assert.Single(pushImm.Diagnostics);
        Assert.Equal("OHM-SYN-001", pushImmDiag.Code.Value);
        Assert.Equal("Syntax error: no operand pattern of 'PUSH' matches 1 operand.", pushImmDiag.Message);
    }

    [Fact]
    public void FixedRegistersConstrainTheirPositions()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var matched = parser.ParseStatement("ADD A,C", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(matched.Success);
        Assert.Equal(new InstructionReference("ADD", 0), matched.Node!.Reference);

        var lenient = parser.ParseStatement("ADD a,c", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lenient.Success);
        Assert.Equal("A", lenient.Node!.Operands[0].Text);

        var other = parser.ParseStatement("ADD B,C", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(other.Success);
        Assert.Equal("OHM-SYN-001", other.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void FixedPortMatchesOnlyItsInnerRegister()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        Assert.True(parser.ParseStatement("IN A,(C)", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
        Assert.True(parser.ParseStatement("IN A,(c)", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient).Success);

        var other = parser.ParseStatement("IN A,(HL)", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(other.Success);
        Assert.Equal("OHM-SYN-001", other.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void FixedIndexBaseSplitsIndexedPatterns()
    {
        var pack = PackWithSplitIndexedForms();
        var parser = Z80SyntaxFixtures.Parser();

        Assert.True(parser.ParseStatement("IXLD (IX+1),A", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);

        var other = parser.ParseStatement("IXLD (IY+1),A", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(other.Success);
        Assert.Equal("OHM-SYN-001", other.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void SymbolsReachTheFirstImmediatePattern()
    {
        var node = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,LABEL", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!;

        Assert.Equal(new InstructionReference("LD", 1), node.Reference);
        Assert.Equal(CpuOperandKind.Symbol, node.Operands[1].Kind);
    }

    [Fact]
    public void ArityMismatchesListTheExpectedCounts()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var ret = parser.ParseStatement("RET A,B", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(ret.Success);
        Assert.Equal("Syntax error: mnemonic 'RET' takes 0 or 1 operands but 2 were given.", ret.Diagnostics[0].Message);

        var nop = parser.ParseStatement("NOP A", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(nop.Success);
        Assert.Equal("Syntax error: mnemonic 'NOP' takes 0 operands but 1 was given.", nop.Diagnostics[0].Message);
    }

    [Fact]
    public void TrailingTriviaAfterAMnemonicIsNotAnOperand()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "RET ", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.True(result.Success);
        Assert.Empty(result.Node!.Operands);
    }

    [Fact]
    public void ConditionSubsetsAreNotNarrowedYet()
    {
        // Real JR takes only NZ/Z/NC/C, but the pack carries no per-pattern
        // condition subsets, so the parser accepts all eight for now.
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "JR PO,$+5", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.True(result.Success);
        Assert.Equal(new InstructionReference("JR", 1), result.Node!.Reference);
    }

    [Fact]
    public void UnknownModesNeverMatchTheirPatterns()
    {
        // Defensive: the loader rejects dangling mode references, so only a
        // hand-built resolved pack can carry one; its patterns simply miss.
        var resolved = new ResolvedCpuPack(
            new CpuPackId("hand"),
            new[] { new CpuPackId("hand") },
            new CpuSubsetId("hand-subset"),
            new AddressModel(16, 8, PackEndianness.LittleEndian),
            Array.Empty<RegisterDefinition>(),
            Array.Empty<ConditionCodeDefinition>(),
            Array.Empty<CpuSubsetId>(),
            Array.Empty<AddressingModeDefinition>(),
            new[]
            {
                new InstructionDefinition(
                    "TST",
                    new[] { new OperandPattern("Nope", CpuOperandValueKind.Integer, 8, null) },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            PackVerificationKit.Empty);

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "TST 5", resolved, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: no operand pattern of 'TST' matches 1 operand.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void InconsistentModesNeverMatchTheirPatterns()
    {
        // The loader checks shape but not value-kind/notation agreement, so a
        // (Register notation, Integer kind) mode loads yet matches nothing.
        var pack = PackFixtures.RootPack(
            "odd",
            "odd-subset",
            instructions: new[]
            {
                new InstructionDefinition(
                    "TST",
                    new[] { new OperandPattern("Odd", CpuOperandValueKind.Register, 8, null) },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            registers: new[] { new RegisterDefinition("A", 8, Array.Empty<string>(), 0) },
            modes: new[] { new AddressingModeDefinition("Odd", CpuOperandValueKind.Integer, OperandNotationKind.Register) });

        var loaded = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(loaded.Success);

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "TST A", loaded.Resolved!, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: no operand pattern of 'TST' matches 1 operand.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void FixedRegistersCannotPinNonRegisterPositions()
    {
        var pack = PackFixtures.RootPack(
            "pinned",
            "pinned-subset",
            instructions: new[]
            {
                new InstructionDefinition(
                    "W",
                    new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, "A") },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                new InstructionDefinition(
                    "W",
                    new[] { new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, "A") },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                new InstructionDefinition(
                    "W",
                    new[] { new OperandPattern("MemImm16", CpuOperandValueKind.Address, 16, "A") },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            registers: Z80SyntaxFixtures.Registers(),
            modes: Z80SyntaxFixtures.Modes());

        var loaded = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(loaded.Success);
        var resolved = loaded.Resolved!;
        var parser = Z80SyntaxFixtures.Parser();

        Assert.False(parser.ParseStatement("W 5", resolved, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
        Assert.False(parser.ParseStatement("W Z", resolved, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
        Assert.False(parser.ParseStatement("W (1000H)", resolved, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
    }

    private static ResolvedCpuPack PackWithSplitIndexedForms()
    {
        var pack = PackFixtures.RootPack(
            "split-index",
            "split-subset",
            instructions: new[]
            {
                new InstructionDefinition(
                    "IXLD",
                    new[]
                    {
                        new OperandPattern("MemIxDisp", CpuOperandValueKind.Address, 16, "IX"),
                        new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                    },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            registers: new[]
            {
                new RegisterDefinition("A", 8, Array.Empty<string>(), 0),
                new RegisterDefinition("IX", 16, Array.Empty<string>(), 0),
                new RegisterDefinition("IY", 16, Array.Empty<string>(), 0),
            },
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("MemIxDisp", CpuOperandValueKind.Address, OperandNotationKind.IndirectIndexed),
            });

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }

    [Fact]
    public void FixedConditionsSelectMatchingPatternRegardlessOfPackOrder()
    {
        // Reverse order (NC, Z, NZ) proves matching is driven by FixedCondition, not fixture ordering.
        var pack = PackWithFixedConditions(
            new[] { "NC", "Z", "NZ" },
            includeOpenFallback: false);
        var parser = Z80SyntaxFixtures.Parser();

        var nc = parser.ParseStatement("JR NC,3", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(nc.Success);
        Assert.Equal(new InstructionReference("JR", 0), nc.Node!.Reference);

        var z = parser.ParseStatement("JR Z,1", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(z.Success);
        Assert.Equal(new InstructionReference("JR", 1), z.Node!.Reference);

        var nz = parser.ParseStatement("JR NZ,5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(nz.Success);
        Assert.Equal(new InstructionReference("JR", 2), nz.Node!.Reference);

        var lenientZ = parser.ParseStatement("jr z,1", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lenientZ.Success);
        Assert.Equal(new InstructionReference("JR", 1), lenientZ.Node!.Reference);

        var unsupportedC = parser.ParseStatement("JR C,5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(unsupportedC.Success);
        Assert.Equal("OHM-SYN-001", Assert.Single(unsupportedC.Diagnostics).Code.Value);
    }

    [Fact]
    public void MoreSpecificFixedPatternWinsOverGeneralPatternRegardlessOfOrder()
    {
        // General (open Cond) is placed BEFORE fixed (Z); specificity must still select the fixed Z pattern.
        var pack = PackWithFixedConditions(
            new[] { "Z" },
            includeOpenFallback: true);
        var parser = Z80SyntaxFixtures.Parser();

        var fixedMatch = parser.ParseStatement("JR Z,1", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(fixedMatch.Success);
        Assert.Equal(new InstructionReference("JR", 1), fixedMatch.Node!.Reference);

        var openMatch = parser.ParseStatement("JR NZ,5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(openMatch.Success);
        Assert.Equal(new InstructionReference("JR", 0), openMatch.Node!.Reference);
    }

    [Fact]
    public void AmbiguousDuplicatePatternsInHandBuiltPackFailClosed()
    {
        var resolved = new ResolvedCpuPack(
            new CpuPackId("ambig"),
            new[] { new CpuPackId("ambig") },
            new CpuSubsetId("ambig-subset"),
            new AddressModel(16, 8, PackEndianness.LittleEndian),
            Array.Empty<RegisterDefinition>(),
            Z80SyntaxFixtures.Conditions(),
            new[] { new CpuSubsetId("ambig-subset") },
            Z80SyntaxFixtures.Modes(),
            new[]
            {
                new InstructionDefinition(
                    "JR",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                        new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                    },
                    PackFixtures.SingleByteRule(0x20),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                new InstructionDefinition(
                    "JR",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                        new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                    },
                    PackFixtures.SingleByteRule(0x28),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            PackVerificationKit.Empty);

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "JR Z,5", resolved, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Null(result.Node);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Contains("ambiguous operand pattern", diagnostic.Message);
    }

    [Fact]
    public void FixedConditionsCannotPinNonConditionPositions()
    {
        var pack = new CpuPack(
            new CpuPackId("pin-cond"),
            CpuPackFormatVersion.Current,
            null,
            new CpuSubsetId("pin-cond-subset"),
            new AddressModel(16, 8, PackEndianness.LittleEndian),
            Z80SyntaxFixtures.Registers(),
            Z80SyntaxFixtures.Conditions(),
            new[] { new CpuSubsetId("pin-cond-subset") },
            Z80SyntaxFixtures.Modes(),
            new[]
            {
                new InstructionDefinition(
                    "W",
                    new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null, "Z") },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                new InstructionDefinition(
                    "W",
                    new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null, "Z") },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            Array.Empty<DeltaItem>(),
            PackVerificationKit.Empty);

        var loaded = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(loaded.Success);
        var parser = Z80SyntaxFixtures.Parser();

        Assert.False(parser.ParseStatement("W A", loaded.Resolved!, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
        Assert.False(parser.ParseStatement("W 5", loaded.Resolved!, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
    }

    private static ResolvedCpuPack PackWithFixedConditions(string[] conditions, bool includeOpenFallback)
    {
        var instructions = new List<InstructionDefinition>();
        if (includeOpenFallback)
        {
            instructions.Add(new InstructionDefinition(
                "JR",
                new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                },
                PackFixtures.SingleByteRule(0x20),
                null,
                Array.Empty<CpuSubsetId>(),
                InstructionStatus.Documented,
                Array.Empty<CpuRevisionId>(),
                EvidenceConfidence.Documented,
                null));
        }

        for (var index = 0; index < conditions.Length; index++)
        {
            instructions.Add(new InstructionDefinition(
                "JR",
                new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, conditions[index]),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                },
                PackFixtures.SingleByteRule(0x20),
                null,
                Array.Empty<CpuSubsetId>(),
                InstructionStatus.Documented,
                Array.Empty<CpuRevisionId>(),
                EvidenceConfidence.Documented,
                null));
        }

        var pack = new CpuPack(
            new CpuPackId("fixed-cond"),
            CpuPackFormatVersion.Current,
            null,
            new CpuSubsetId("fixed-cond-subset"),
            new AddressModel(16, 8, PackEndianness.LittleEndian),
            Array.Empty<RegisterDefinition>(),
            Z80SyntaxFixtures.Conditions(),
            new[] { new CpuSubsetId("fixed-cond-subset") },
            Z80SyntaxFixtures.Modes(),
            instructions,
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            Array.Empty<DeltaItem>(),
            PackVerificationKit.Empty);

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }
}
