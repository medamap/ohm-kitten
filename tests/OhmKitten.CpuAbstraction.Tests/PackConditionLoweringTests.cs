using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackConditionLoweringTests
{
    [Fact]
    public void ComparisonLowersToChecksPlusRelativeBranch()
    {
        var pack = SyntheticPack();
        var site = Z80LoweringFixtures.Site(0, 6, "..br0");
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("R", 7),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            site);

        Assert.Empty(result.Diagnostics);
        Assert.Same(site.Provenance, result.Provenance);
        Assert.Equal(2, result.Steps.Count);

        var check = result.Steps[0];
        Assert.Equal(new InstructionReference("CMP", 0), check.Reference);
        Assert.Equal(2, check.Operands.Count);
        Assert.Equal(CpuOperandKind.Register, check.Operands[0].Kind);
        Assert.Equal("R", check.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Literal, check.Operands[1].Kind);
        Assert.Equal(7u, check.Operands[1].Literal!.Value);
        Assert.Equal("7", check.Operands[1].Literal!.OriginalText);
        Assert.Equal("CMP R, 7", check.SourceText);
        Assert.True(check.IsValid);

        var branch = result.Steps[1];
        Assert.Equal(new InstructionReference("RB", 0), branch.Reference);
        Assert.Equal(2, branch.Operands.Count);
        Assert.Equal(CpuOperandKind.Condition, branch.Operands[0].Kind);
        Assert.Equal("SKIP", branch.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Symbol, branch.Operands[1].Kind);
        Assert.Equal("..skip_1", branch.Operands[1].Text);
        Assert.Equal("RB SKIP, ..skip_1", branch.SourceText);
        Assert.True(branch.IsValid);
    }

    [Fact]
    public void FirstMatchWinsInPackOrder()
    {
        var pack = SyntheticPack(
            BranchOutOfRangeAction.Fallback,
            new[] { SynEqWithBranch("SKIP", "First"), SynEqWithBranch("NFLAG", "Second") });
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("R", 7),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal("SKIP", result.Steps[1].Operands[0].Text);
    }

    [Fact]
    public void BareConditionLowersBranchOnly()
    {
        var pack = SyntheticPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Bare("FLAG"),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(10, 40, "..br0"));

        Assert.Empty(result.Diagnostics);
        var branch = Assert.Single(result.Steps);
        Assert.Equal(new InstructionReference("AB", 0), branch.Reference);
        Assert.Equal("AB NFLAG, ..skip_1", branch.SourceText);
    }

    [Theory]
    [InlineData(CpuBranchPolicy.Relative)]
    [InlineData(CpuBranchPolicy.Absolute)]
    [InlineData(CpuBranchPolicy.Automatic)]
    public void StructuralFallbackIgnoresPolicy(CpuBranchPolicy policy)
    {
        // SynBare has no relative form (the PE/PO/M/P shape): every policy
        // takes the absolute form without consulting range rules.
        var pack = SyntheticPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Bare("FLAG"),
            policy,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(10, 40, "..br0"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new InstructionReference("AB", 0), Assert.Single(result.Steps).Reference);
    }

    [Fact]
    public void AutomaticFallsBackOutOfRange()
    {
        var pack = SyntheticPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("R", 7),
            CpuBranchPolicy.Automatic,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 100, "..br0"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(new InstructionReference("CMP", 0), result.Steps[0].Reference);
        Assert.Equal(new InstructionReference("AB", 0), result.Steps[1].Reference);
        Assert.Equal("AB SKIP, ..skip_1", result.Steps[1].SourceText);
    }

    [Fact]
    public void RelativeIsStrictOutOfRange()
    {
        var pack = SyntheticPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("R", 7),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 100, "..br0"));

        Assert.Empty(result.Steps);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-GEN-004", diagnostic.Code.Value);
        Assert.Equal(
            "Relative eror: branch 'RB' cannot reach 100 from 2 (displacement 96 exceeds -4..4).",
            diagnostic.Message);
        var paired = Assert.Single(result.ProvenanceDiagnostics);
        Assert.Equal(diagnostic, paired.Diagnostic);
        Assert.Same(result.Provenance, paired.Provenance);
    }

    [Fact]
    public void AutomaticHonorsErrorAction()
    {
        var pack = SyntheticPack(BranchOutOfRangeAction.Error);
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("R", 7),
            CpuBranchPolicy.Automatic,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 100, "..br0"));

        Assert.Empty(result.Steps);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-GEN-004", diagnostic.Code.Value);
        Assert.Equal(
            "Relative eror: branch 'RB' cannot reach 100 from 2 (displacement 96 exceeds -4..4).",
            diagnostic.Message);
    }

    [Fact]
    public void AutomaticWithoutAbsoluteIsPackGap()
    {
        var pack = SyntheticPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Ne("R", 7),
            CpuBranchPolicy.Automatic,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 100, "..br0"));

        Assert.Empty(result.Steps);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Equal("Lowering rule 'SynEqNoAbs' has no absolute branch form.", diagnostic.Message);
    }

    [Fact]
    public void AbsolutePolicySkipsRangeCheck()
    {
        var pack = SyntheticPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("R", 7),
            CpuBranchPolicy.Absolute,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 100, "..br0"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new InstructionReference("AB", 0), result.Steps[1].Reference);
    }

    [Fact]
    public void NoRuleDiagnostics()
    {
        var pack = SyntheticPack();
        var lowering = PackFixtures.Lowering();

        var conjunction = CpuConditionNode.Operation(
            CpuConditionOperator.And,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("R")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(1)));
        var anded = lowering.Lower(
            conjunction, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0"));
        Assert.Empty(anded.Steps);
        Assert.Equal("No lowering rule covers 'And' conditions.", Assert.Single(anded.Diagnostics).Message);

        var Lesser = CpuConditionNode.Operation(
            CpuConditionOperator.Less,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("R")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(1)));
        var lessened = lowering.Lower(
            Lesser, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0"));
        Assert.Equal("No lowering rule covers 'Less' conditions.", Assert.Single(lessened.Diagnostics).Message);

        var bare = lowering.Lower(
            Z80LoweringFixtures.Bare("ZZZ"), CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0"));
        Assert.Equal("No lowering rule covers bare condition 'ZZZ'.", Assert.Single(bare.Diagnostics).Message);

        var constant = lowering.Lower(
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(5)), CpuBranchPolicy.Relative, pack,
            CpuAssemblyState.Empty, Z80LoweringFixtures.Site(0, 6, "..br0"));
        Assert.Equal("No lowering rule covers constant conditions.", Assert.Single(constant.Diagnostics).Message);

        var address = lowering.Lower(
            CpuConditionNode.Leaf(CpuConditionTerm.CurrentAddress()), CpuBranchPolicy.Relative, pack,
            CpuAssemblyState.Empty, Z80LoweringFixtures.Site(0, 6, "..br0"));
        Assert.Equal("No lowering rule covers current-address conditions.", Assert.Single(address.Diagnostics).Message);

        Assert.All(
            new[] { anded, lessened, bare, constant, address },
            outcome => Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(outcome.Diagnostics).Code.Value));
    }

    [Fact]
    public void WidthOverflowIsOutOfRange()
    {
        var pack = SyntheticPack();
        var lowering = PackFixtures.Lowering();

        var narrow = lowering.Lower(
            Z80LoweringFixtures.Eq("R", 511), CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0"));
        Assert.Empty(narrow.Steps);
        var nearly = Assert.Single(narrow.Diagnostics);
        Assert.Equal("OHM-GEN-003", nearly.Code.Value);
        Assert.Equal("Out of renge: condition value 511 does not fit 8 bits.", nearly.Message);

        var wide = lowering.Lower(
            Z80LoweringFixtures.Eq("W", 65536), CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0", "..br1"));
        var widely = Assert.Single(wide.Diagnostics);
        Assert.Equal("OHM-GEN-003", widely.Code.Value);
        Assert.Equal("Out of renge: condition value 65536 does not fit 16 bits.", widely.Message);
    }

    [Fact]
    public void LiteralSpellingPreserved()
    {
        var pack = SyntheticPack();
        var spelling = new CpuOperandLiteral(7, "07", 10, 2, false, false);
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.EqLiteral("R", spelling),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0"));

        Assert.Empty(result.Diagnostics);
        var literal = result.Steps[0].Operands[1].Literal!;
        Assert.Equal("07", literal.OriginalText);
        Assert.Equal(10, literal.Radix);
        Assert.Equal(2, literal.Digits);
        Assert.Equal("CMP R, 07", result.Steps[0].SourceText);
    }

    [Fact]
    public void ProvenanceTravelsWithStepsAndDiagnostics()
    {
        var pack = SyntheticPack();
        var lowering = PackFixtures.Lowering();

        var near = Z80LoweringFixtures.Site(0, 6, "..br0");
        var lowered = lowering.Lower(
            Z80LoweringFixtures.Eq("R", 7), CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, near);
        Assert.Same(near.Provenance, lowered.Provenance);

        var far = Z80LoweringFixtures.Site(0, 100, "..br0");
        var failed = lowering.Lower(
            Z80LoweringFixtures.Eq("R", 7), CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, far);
        Assert.Same(far.Provenance, failed.Provenance);
        var paired = Assert.Single(failed.ProvenanceDiagnostics);
        Assert.Equal("OHM-GEN-004", paired.Diagnostic.Code.Value);
        Assert.Same(far.Provenance, paired.Provenance);
    }

    [Fact]
    public void InvalidInputsThrowOrDiagnose()
    {
        var pack = SyntheticPack();
        var lowering = PackFixtures.Lowering();
        var condition = Z80LoweringFixtures.Eq("R", 7);
        var site = Z80LoweringFixtures.Site(0, 6, "..br0");

        Assert.Throws<ArgumentNullException>(() => lowering.Lower(null!, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, site));
        Assert.Throws<ArgumentNullException>(() => lowering.Lower(condition, CpuBranchPolicy.Relative, null!, CpuAssemblyState.Empty, site));
        Assert.Throws<ArgumentNullException>(() => lowering.Lower(condition, CpuBranchPolicy.Relative, pack, null!, site));
        Assert.Throws<ArgumentNullException>(() => lowering.Lower(condition, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, null!));
        Assert.Throws<ArgumentException>(() => lowering.Lower(
            condition, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            new PackLoweringSite(site.Provenance, -1, 6, "..skip_1", new[] { "..br0" })));
        Assert.Throws<ArgumentOutOfRangeException>(() => lowering.Lower(
            condition, (CpuBranchPolicy)99, pack, CpuAssemblyState.Empty, site));
        Assert.Throws<ArgumentException>(() => lowering.Lower(
            condition, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6)));

        var malformed = lowering.Lower(
            CpuConditionNode.Leaf(CpuConditionTerm.FromName(" ")), CpuBranchPolicy.Relative, pack,
            CpuAssemblyState.Empty, site);
        Assert.Empty(malformed.Steps);
        Assert.Equal("The condition is malformed.", Assert.Single(malformed.Diagnostics).Message);
    }

    [Fact]
    public void HandBuiltGapsDiagnoseNeverThrow()
    {
        var pack = new ResolvedCpuPack(
            new CpuPackId("hand"),
            new[] { new CpuPackId("hand") },
            new CpuSubsetId("test"),
            new AddressModel(16, 8, PackEndianness.LittleEndian),
            new[] { new RegisterDefinition("R", 8, Array.Empty<string>(), 0) },
            new[] { new ConditionCodeDefinition("SKIP", 0) },
            Array.Empty<CpuSubsetId>(),
            Array.Empty<AddressingModeDefinition>(),
            Array.Empty<InstructionDefinition>(),
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            new[]
            {
                new ConditionLoweringRule(
                    "Bad",
                    ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "R", 8),
                    new[]
                    {
                        new ConditionLoweringStep(
                            new InstructionReference("NOPE", 0),
                            new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null) }),
                    },
                    "SKIP",
                    new InstructionReference("RB", 0),
                    null),
            },
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            PackVerificationKit.Empty);

        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("R", 7),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 6, "..br0"));

        Assert.Empty(result.Steps);
        Assert.Equal(
            "Instruction 'NOPE#0' is not defined by pack 'hand'.",
            Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void MultiBranchMixedReachFallsBackUniformly()
    {
        // SynSplit is unchained: both positions skip. Target 9 puts the
        // first position out (displacement 5) while the second reaches (1):
        // one uniform form still, never mixed.
        var pack = SyntheticPack();
        var lowering = PackFixtures.Lowering();

        var fallen = lowering.Lower(
            Z80LoweringFixtures.Eq("W", 0x1234), CpuBranchPolicy.Automatic, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 9, "..br0", "..br1"));
        Assert.Empty(fallen.Diagnostics);
        Assert.Equal(4, fallen.Steps.Count);
        Assert.Equal(new InstructionReference("AB", 0), fallen.Steps[1].Reference);
        Assert.Equal(new InstructionReference("AB", 0), fallen.Steps[3].Reference);
        Assert.Equal("..skip_1", fallen.Steps[1].Operands[1].Text);
        Assert.Equal("..skip_1", fallen.Steps[3].Operands[1].Text);

        var strict = lowering.Lower(
            Z80LoweringFixtures.Eq("W", 0x1234), CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 9, "..br0", "..br1"));
        Assert.Empty(strict.Steps);
        Assert.Equal(
            "Relative eror: branch 'RB' cannot reach 9 from 2 (displacement 5 exceeds -4..4).",
            Assert.Single(strict.Diagnostics).Message);
    }

    [Fact]
    public void ChainedBranchesShareUniformFallback()
    {
        var pack = SyntheticPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Ne("W", 0x1234),
            CpuBranchPolicy.Automatic,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0, 100, "..br0", "..br1"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(4, result.Steps.Count);
        Assert.Equal(new InstructionReference("AB", 0), result.Steps[1].Reference);
        Assert.Equal(new InstructionReference("AB", 0), result.Steps[3].Reference);
        Assert.Equal("..br1", result.Steps[1].Operands[1].Text);
        Assert.Equal("..skip_1", result.Steps[3].Operands[1].Text);
    }

    [Fact]
    public void AEq8LowersCpPlusJrNz()
    {
        // OBJ §1-1 ($3F88): the CP 08h at $3F83 feeds JR NZ. The OBJ leaves
        // three bytes between them; the test lays the lowering contiguously
        // and pins the pairing, not the gap.
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("A", 8),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x100, 0x106, "..br0"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(new InstructionReference("CP", 0), result.Steps[0].Reference);
        Assert.Equal("CP 8", result.Steps[0].SourceText);
        Assert.Equal(new InstructionReference("JR", 0), result.Steps[1].Reference);
        Assert.Equal(CpuOperandKind.Condition, result.Steps[1].Operands[0].Kind);
        Assert.Equal("NZ", result.Steps[1].Operands[0].Text);
        Assert.Equal("JR NZ, ..skip_1", result.Steps[1].SourceText);

        var encoder = PackFixtures.Encoder();
        var check = encoder.Encode(
            result.Steps[0],
            Z80NativeFixtures.Resolve(result.Steps[0]),
            pack,
            CpuAssemblyState.Empty);
        Assert.Equal(new byte[] { 0xFE, 0x08 }, check.Bytes);
    }

    [Fact]
    public void CNe7LowersLdCpJrZ()
    {
        // OBJ §1-2 ($451A): 79 FE 07 28 01. The session resolves the JR
        // displacement (+1 here); the test feeds it back to prove the bytes.
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Ne("C", 7),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x451A, 0x4520, "..br0"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, result.Steps.Count);
        Assert.Equal(new InstructionReference("LD", 0), result.Steps[0].Reference);
        Assert.Equal("LD A, C", result.Steps[0].SourceText);
        Assert.Equal(new InstructionReference("CP", 0), result.Steps[1].Reference);
        Assert.Equal("CP 7", result.Steps[1].SourceText);
        Assert.Equal(new InstructionReference("JR", 1), result.Steps[2].Reference);
        Assert.Equal("Z", result.Steps[2].Operands[0].Text);
        Assert.Equal("JR Z, ..skip_1", result.Steps[2].SourceText);

        var encoder = PackFixtures.Encoder();
        var load = encoder.Encode(
            result.Steps[0], Z80NativeFixtures.Resolve(result.Steps[0]), pack, CpuAssemblyState.Empty);
        var compare = encoder.Encode(
            result.Steps[1], Z80NativeFixtures.Resolve(result.Steps[1]), pack, CpuAssemblyState.Empty);
        var skip = encoder.Encode(
            result.Steps[2],
            new CpuResolvedOperands(new CpuResolvedOperand[]
            {
                CpuResolvedOperand.ConditionCode(0),
                CpuResolvedOperand.Integer(1, null),
            }),
            pack,
            CpuAssemblyState.Empty);
        Assert.Equal(new byte[] { 0x79 }, load.Bytes);
        Assert.Equal(new byte[] { 0xFE, 0x07 }, compare.Bytes);
        Assert.Equal(new byte[] { 0x28, 0x01 }, skip.Bytes);
    }

    [Fact]
    public void HlEqLowersChainedSplitCompare()
    {
        // OBJ §1-8 ($6446): 7C FE 78 20 03 7D FE 00 20 06. The first branch
        // chains to the second position (+3); only the second skips (+6).
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("HL", 0x7800),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x6446, 0x6456, "..br0", "..br1"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(6, result.Steps.Count);
        Assert.Equal("LD A, H", result.Steps[0].SourceText);
        Assert.Equal("CP 120", result.Steps[1].SourceText);
        Assert.Equal(new InstructionReference("JR", 0), result.Steps[2].Reference);
        Assert.Equal("NZ", result.Steps[2].Operands[0].Text);
        Assert.Equal("..br1", result.Steps[2].Operands[1].Text);
        Assert.Equal("LD A, L", result.Steps[3].SourceText);
        Assert.Equal("CP 0", result.Steps[4].SourceText);
        Assert.Equal("..skip_1", result.Steps[5].Operands[1].Text);
        Assert.Equal("JR NZ, ..skip_1", result.Steps[5].SourceText);

        var encoder = PackFixtures.Encoder();
        var high = encoder.Encode(
            result.Steps[0], Z80NativeFixtures.Resolve(result.Steps[0]), pack, CpuAssemblyState.Empty);
        var highCompare = encoder.Encode(
            result.Steps[1], Z80NativeFixtures.Resolve(result.Steps[1]), pack, CpuAssemblyState.Empty);
        var low = encoder.Encode(
            result.Steps[3], Z80NativeFixtures.Resolve(result.Steps[3]), pack, CpuAssemblyState.Empty);
        var lowCompare = encoder.Encode(
            result.Steps[4], Z80NativeFixtures.Resolve(result.Steps[4]), pack, CpuAssemblyState.Empty);
        var chain = encoder.Encode(
            result.Steps[2],
            new CpuResolvedOperands(new CpuResolvedOperand[]
            {
                CpuResolvedOperand.ConditionCode(0),
                CpuResolvedOperand.Integer(3, null),
            }),
            pack,
            CpuAssemblyState.Empty);
        var skip = encoder.Encode(
            result.Steps[5],
            new CpuResolvedOperands(new CpuResolvedOperand[]
            {
                CpuResolvedOperand.ConditionCode(0),
                CpuResolvedOperand.Integer(6, null),
            }),
            pack,
            CpuAssemblyState.Empty);
        Assert.Equal(new byte[] { 0x7C }, high.Bytes);
        Assert.Equal(new byte[] { 0xFE, 0x78 }, highCompare.Bytes);
        Assert.Equal(new byte[] { 0x20, 0x03 }, chain.Bytes);
        Assert.Equal(new byte[] { 0x7D }, low.Bytes);
        Assert.Equal(new byte[] { 0xFE, 0x00 }, lowCompare.Bytes);
        Assert.Equal(new byte[] { 0x20, 0x06 }, skip.Bytes);
    }

    [Fact]
    public void BareCLowersJrNc()
    {
        // OBJ §1-5 ($4E8B): 30 03 with no check sequence.
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Bare("C"),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x4E8B, 0x4E90, "..br0"));

        Assert.Empty(result.Diagnostics);
        var branch = Assert.Single(result.Steps);
        Assert.Equal(new InstructionReference("JR", 2), branch.Reference);
        Assert.Equal("NC", branch.Operands[0].Text);
        Assert.Equal("JR NC, ..skip_1", branch.SourceText);

        var skip = PackFixtures.Encoder().Encode(
            branch,
            new CpuResolvedOperands(new CpuResolvedOperand[]
            {
                CpuResolvedOperand.ConditionCode(0),
                CpuResolvedOperand.Integer(3, null),
            }),
            pack,
            CpuAssemblyState.Empty);
        Assert.Equal(new byte[] { 0x30, 0x03 }, skip.Bytes);
    }

    [Fact]
    public void UnevidencedStaysUnfixed()
    {
        // Only the four OBJ rows exist: neighboring shapes fail closed with
        // no rule instead of guessing sequences.
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var lowering = PackFixtures.Lowering();
        var site = Z80LoweringFixtures.Site(0x100, 0x106, "..br0");

        var conditions = new CpuConditionNode[]
        {
            Z80LoweringFixtures.Eq("C", 5),
            Z80LoweringFixtures.Eq("B", 5),
            Z80LoweringFixtures.Ne("A", 5),
            Z80LoweringFixtures.Bare("NZ"),
            Z80LoweringFixtures.Eq("BC", 5),
        };

        for (var index = 0; index < conditions.Length; index++)
        {
            var result = lowering.Lower(conditions[index], CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, site);
            Assert.Empty(result.Steps);
            Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        }
    }

    [Fact]
    public void Z80RelativeOutOfRangeIsGen004()
    {
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("A", 8),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x100, 0x500, "..br0"));

        Assert.Empty(result.Steps);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-GEN-004", diagnostic.Code.Value);
        Assert.Equal(
            "Relative eror: branch 'JR' cannot reach 1280 from 258 (displacement 1020 exceeds -126..129).",
            diagnostic.Message);
    }

    [Fact]
    public void Z80AutomaticFarNeedsAbsolute()
    {
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("A", 8),
            CpuBranchPolicy.Automatic,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x100, 0x500, "..br0"));

        Assert.Empty(result.Steps);
        Assert.Equal(
            "Lowering rule 'AEqImm8' has no absolute branch form.",
            Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void Z80AbsoluteNeedsForm()
    {
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("A", 8),
            CpuBranchPolicy.Absolute,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x100, 0x106, "..br0"));

        Assert.Empty(result.Steps);
        Assert.Equal(
            "Lowering rule 'AEqImm8' has no absolute branch form.",
            Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void HlValueOverflowIsGen003()
    {
        var pack = Z80LoweringFixtures.Z80LoweringPack();
        var result = PackFixtures.Lowering().Lower(
            Z80LoweringFixtures.Eq("HL", 0x1_0000),
            CpuBranchPolicy.Relative,
            pack,
            CpuAssemblyState.Empty,
            Z80LoweringFixtures.Site(0x6446, 0x6456, "..br0", "..br1"));

        Assert.Empty(result.Steps);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-GEN-003", diagnostic.Code.Value);
        Assert.Equal("Out of renge: condition value 65536 does not fit 16 bits.", diagnostic.Message);
    }

    private static ResolvedCpuPack SyntheticPack(
        BranchOutOfRangeAction action = BranchOutOfRangeAction.Fallback,
        IReadOnlyList<ConditionLoweringRule>? rules = null)
    {
        var pack = PackFixtures.RootPack(
            "synthetic",
            "syn",
            instructions: new[]
            {
                Define(
                    "CMP",
                    new[]
                    {
                        new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                        new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                    },
                    2),
                Define(
                    "RB",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                        new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                    },
                    2),
                Define(
                    "AB",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                        new OperandPattern("Addr16", CpuOperandValueKind.Address, 16, null),
                    },
                    3),
            },
            registers: new[]
            {
                new RegisterDefinition("R", 8, Array.Empty<string>(), 0),
                new RegisterDefinition("W", 16, Array.Empty<string>(), 1),
            },
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Addr16", CpuOperandValueKind.Address, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition),
            },
            subsets: new[] { new CpuSubsetId("syn") },
            branchRules: new[]
            {
                new BranchRangeRule("RB", -4, 4, action, "AB"),
                new BranchRangeRule("AB", -1000, 1000, BranchOutOfRangeAction.Error, null),
            },
            loweringRules: rules ?? new[] { SynEq(), SynBare(), SynEqNoAbs(), SynSplit(), SynChain() });
        pack = WithConditions(pack);

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        if (!result.Success || result.Resolved is null)
        {
            var detail = result.Diagnostics.Count == 0
                ? "no diagnostics"
                : result.Diagnostics[0].Message;
            throw new InvalidOperationException(string.Concat("The synthetic pack must resolve: ", detail));
        }

        return result.Resolved;
    }

    private static ConditionLoweringRule SynEq() => SynEqWithBranch("SKIP", "SynEq");

    private static ConditionLoweringRule SynEqWithBranch(string branchCondition, string name = "SynEq") => new(
        name,
        ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "R", 8),
        new[]
        {
            new ConditionLoweringStep(
                new InstructionReference("CMP", 0),
                new[]
                {
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null),
                }),
        },
        branchCondition,
        new InstructionReference("RB", 0),
        new InstructionReference("AB", 0));

    private static ConditionLoweringRule SynBare() => new(
        "SynBare",
        ConditionLoweringTrigger.BareCondition("FLAG"),
        Array.Empty<ConditionLoweringStep>(),
        "NFLAG",
        null,
        new InstructionReference("AB", 0));

    private static ConditionLoweringRule SynEqNoAbs() => new(
        "SynEqNoAbs",
        ConditionLoweringTrigger.Comparison(CpuConditionOperator.NotEqual, 8, "R", 8),
        new[]
        {
            new ConditionLoweringStep(
                new InstructionReference("CMP", 0),
                new[]
                {
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null),
                }),
        },
        "SKIP",
        new InstructionReference("RB", 0),
        null);

    private static ConditionLoweringRule SynSplit() => new(
        "SynSplit",
        ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 16, "W", 16),
        new[]
        {
            new ConditionLoweringStep(
                new InstructionReference("CMP", 0),
                new[]
                {
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "R"),
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateHighByte, null),
                }),
            new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>()),
            new ConditionLoweringStep(
                new InstructionReference("CMP", 0),
                new[]
                {
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "R"),
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateLowByte, null),
                }),
            new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>()),
        },
        "SKIP",
        new InstructionReference("RB", 0),
        new InstructionReference("AB", 0));

    private static ConditionLoweringRule SynChain() => new(
        "SynChain",
        ConditionLoweringTrigger.Comparison(CpuConditionOperator.NotEqual, 16, "W", 16),
        new[]
        {
            new ConditionLoweringStep(
                new InstructionReference("CMP", 0),
                new[]
                {
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "R"),
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateHighByte, null),
                }),
            new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>(), true),
            new ConditionLoweringStep(
                new InstructionReference("CMP", 0),
                new[]
                {
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "R"),
                    new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateLowByte, null),
                }),
            new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>()),
        },
        "SKIP",
        new InstructionReference("RB", 0),
        new InstructionReference("AB", 0));

    private static InstructionDefinition Define(string mnemonic, OperandPattern[] operands, int bytes) => new(
        mnemonic,
        operands,
        ByteRule(bytes),
        null,
        Array.Empty<CpuSubsetId>(),
        InstructionStatus.Documented,
        Array.Empty<CpuRevisionId>(),
        EvidenceConfidence.Documented,
        null);

    private static EncodingRule ByteRule(int bytes)
    {
        var words = new EncodingWord[bytes];
        for (var index = 0; index < bytes; index++)
        {
            words[index] = new EncodingWord(
                8,
                new[] { new EncodingField("b", 8, 0, FieldValueSource.Fixed(0)) },
                null);
        }

        return new EncodingRule(words);
    }

    private static CpuPack WithConditions(CpuPack pack) =>
        new(
            pack.PackId,
            pack.FormatVersion,
            pack.BasePackId,
            pack.OwnSubset,
            pack.AddressModel,
            pack.Registers,
            new[]
            {
                new ConditionCodeDefinition("FLAG", 0),
                new ConditionCodeDefinition("SKIP", 1),
                new ConditionCodeDefinition("NFLAG", 2),
            },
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
}
