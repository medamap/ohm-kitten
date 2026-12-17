using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class ConditionLoweringFullTableTests
{
    private static readonly Lazy<ResolvedCpuPack> ShippedZ80 = new(LoadShippedZ80Pack);

    private static ResolvedCpuPack LoadShippedZ80Pack()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "packs", "z80", "z80.pack.json");
            if (File.Exists(candidate))
            {
                var reader = new CpuPackJsonReader();
                var loader = PackFixtures.Loader();
                var pack = reader.Read(File.ReadAllText(candidate));
                var result = loader.Resolve(pack, Array.Empty<CpuPack>());
                Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
                return result.Resolved!;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate packs/z80/z80.pack.json.");
    }

    private static PackLoweringSite MakeSite(int baseAddr, int targetAddr, int branchCount = 1, bool branchOnTrue = false, string? fallThrough = null)
    {
        var prov = LineProvenance.FromOrigin(new SourceLocation("test.asm", 1, 1));
        var labels = Enumerable.Range(1, branchCount).Select(i => $"..__B{i}").ToArray();
        return new PackLoweringSite(prov, baseAddr, targetAddr, "..__SKIP", labels, branchOnTrue, fallThrough);
    }

    [Fact]
    public void ShippedZ80Pack_LoweringRules_AreAllEvidenceRatedWithNoUnverifiedGuesses()
    {
        var pack = ShippedZ80.Value;
        Assert.True(pack.LoweringRules.Count >= 1000, $"Expected full lowering table, got {pack.LoweringRules.Count}.");
        Assert.DoesNotContain(pack.LoweringRules, r => r.Confidence == EvidenceConfidence.Unverified);
        Assert.Contains(pack.LoweringRules, r => r.Confidence == EvidenceConfidence.Corroborated);
        Assert.Contains(pack.LoweringRules, r => r.Confidence == EvidenceConfidence.Documented);
    }

    [Theory]
    [InlineData("Z", "NZ", "JR")]
    [InlineData("NZ", "Z", "JR")]
    [InlineData("C", "NC", "JR")]
    [InlineData("NC", "C", "JR")]
    [InlineData("PO", "PE", "JP")]
    [InlineData("PE", "PO", "JP")]
    [InlineData("PV", "PO", "JP")]
    [InlineData("P", "M", "JP")]
    [InlineData("M", "P", "JP")]
    public void BareFlags_LowerWithExpectedBranchConditionAndStructuralAbsoluteFallback(string flag, string expectedSkipCc, string expectedMnemonic)
    {
        var pack = ShippedZ80.Value;
        var lowering = PackFixtures.Lowering();
        var cond = CpuConditionNode.Leaf(CpuConditionTerm.FromName(flag));
        var result = lowering.Lower(cond, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));

        Assert.Empty(result.Diagnostics);
        Assert.Single(result.Steps);
        Assert.Equal(expectedMnemonic, result.Steps[0].Reference.Mnemonic);
        Assert.Equal(expectedSkipCc, result.Steps[0].Operands[0].Text);
    }

    [Fact]
    public void ZeroLiteralOptimization_DistinguishesPlainZeroFromHexZero()
    {
        var pack = ShippedZ80.Value;
        var lowering = PackFixtures.Lowering();

        // C = 0 (plain decimal 0) -> INC C ; DEC C ; JR NZ
        var plainZero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var condPlain = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("C")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0, plainZero)));
        var resPlain = lowering.Lower(condPlain, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resPlain.Diagnostics);
        Assert.Equal(new[] { "INC", "DEC", "JR" }, resPlain.Steps.Select(s => s.Reference.Mnemonic).ToArray());

        // C = 00H (hex zero) -> LD A, C ; CP 00H ; JR NZ
        var hexZero = new CpuOperandLiteral(0, "00H", 16, 2, false, true);
        var condHex = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("C")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0, hexZero)));
        var resHex = lowering.Lower(condHex, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resHex.Diagnostics);
        Assert.Equal(new[] { "LD", "CP", "JR" }, resHex.Steps.Select(s => s.Reference.Mnemonic).ToArray());
        Assert.Equal("00H", resHex.Steps[1].Operands[0].Literal!.OriginalText);
    }

    [Theory]
    [InlineData(CpuConditionOperator.LessOrEqual, "A", 0xFFu)]
    [InlineData(CpuConditionOperator.Greater, "A", 0xFFu)]
    [InlineData(CpuConditionOperator.LessOrEqual, "HL", 0xFFFFu)]
    [InlineData(CpuConditionOperator.Greater, "HL", 0xFFFFu)]
    public void GenerationConstraint_ForbiddenMaxValueForLeAndGt_FailsClosedWithGen003(
        CpuConditionOperator op, string reg, uint forbiddenValue)
    {
        var pack = ShippedZ80.Value;
        var lowering = PackFixtures.Lowering();
        var cond = CpuConditionNode.Operation(
            op,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName(reg)),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(forbiddenValue)));
        var result = lowering.Lower(cond, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));

        Assert.Empty(result.Steps);
        Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-GEN-003", result.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void BitTest_RegisterMemoryAndForbiddenHalfRegister_BehavePerManual()
    {
        var pack = ShippedZ80.Value;
        var lowering = PackFixtures.Lowering();

        // BIT(2, B) = 0 -> BIT 2, B ; JR NZ
        var bitB = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.BitTestRegister(2, "B")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0)));
        var resB = lowering.Lower(bitB, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resB.Diagnostics);
        Assert.Equal(new[] { "BIT", "JR" }, resB.Steps.Select(s => s.Reference.Mnemonic).ToArray());
        Assert.Equal(2u, resB.Steps[0].Operands[0].Literal!.Value);
        Assert.Equal("B", resB.Steps[0].Operands[1].Text);
        Assert.Equal("NZ", resB.Steps[1].Operands[0].Text);

        // BIT(3, (DE)) = 1 -> LD A, (DE) ; BIT 3, A ; JR Z
        var bitDe = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.BitTestMemory(3, "(DE)", CpuOperand.Expression("(DE)"))),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(1)));
        var resDe = lowering.Lower(bitDe, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resDe.Diagnostics);
        Assert.Equal(new[] { "LD", "BIT", "JR" }, resDe.Steps.Select(s => s.Reference.Mnemonic).ToArray());
        Assert.Equal("Z", resDe.Steps[2].Operands[0].Text);

        // BIT(0, IXH) = 0 -> forbidden by manual L1482 -> fail-closed OHM-PCK-001
        var bitIxh = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.BitTestRegister(0, "IXH")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0)));
        var resIxh = lowering.Lower(bitIxh, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resIxh.Steps);
        Assert.Single(resIxh.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, resIxh.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void UndeterminedForms_FailClosedWithoutGuessing()
    {
        var pack = ShippedZ80.Value;
        var lowering = PackFixtures.Lowering();

        // IX = 0 (undetermined)
        var ixZero = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("IX")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0)));
        var resIx = lowering.Lower(ixZero, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resIx.Steps);
        Assert.Single(resIx.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, resIx.Diagnostics[0].Code.Value);

        // A <= B (register-register <= is undetermined)
        var regLe = CpuConditionNode.Operation(
            CpuConditionOperator.LessOrEqual,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("A")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("B")));
        var resRegLe = lowering.Lower(regLe, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resRegLe.Steps);
        Assert.Single(resRegLe.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, resRegLe.Diagnostics[0].Code.Value);

        // B = A (right operand A is forbidden by manual L1407)
        var rightA = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("B")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("A")));
        var resRightA = lowering.Lower(rightA, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(resRightA.Steps);
        Assert.Single(resRightA.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, resRightA.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void SixteenBit_HlEqualAndHlNotEqualBc_PreserveChainAndFallThroughSemantics()
    {
        var pack = ShippedZ80.Value;
        var lowering = PackFixtures.Lowering();

        // HL = $7800 (OHM-0023 §1-8 corroborated 2-branch chain)
        var hlEq = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("HL")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0x7800)));
        var resEq = lowering.Lower(hlEq, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x6446, 0x6456, branchCount: 2));
        Assert.Empty(resEq.Diagnostics);
        Assert.Equal(new[] { "LD", "CP", "JR", "LD", "CP", "JR" }, resEq.Steps.Select(s => s.Reference.Mnemonic).ToArray());
        Assert.Equal("..__B2", resEq.Steps[2].Operands[1].Text);
        Assert.Equal("..__SKIP", resEq.Steps[5].Operands[1].Text);

        // HL <> BC (OHMZ80 OBJ $3555 corroborated fall-through short-circuit)
        var hlNeBc = CpuConditionNode.Operation(
            CpuConditionOperator.NotEqual,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("HL")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("BC")));
        var resNe = lowering.Lower(hlNeBc, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3555, 0x3590, branchCount: 2, fallThrough: "..__FT"));
        Assert.Empty(resNe.Diagnostics);
        Assert.Equal(new[] { "LD", "CP", "JR", "LD", "CP", "JR" }, resNe.Steps.Select(s => s.Reference.Mnemonic).ToArray());
        Assert.Equal("NZ", resNe.Steps[2].Operands[0].Text);
        Assert.Equal("..__FT", resNe.Steps[2].Operands[1].Text);
        Assert.Equal("Z", resNe.Steps[5].Operands[0].Text);
        Assert.Equal("..__SKIP", resNe.Steps[5].Operands[1].Text);
    }
}
