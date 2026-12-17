using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class NotationOptimizationBoundaryTests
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

    private static PackLoweringSite MakeSite(int baseAddr, int targetAddr, int branchCount = 1)
    {
        var prov = LineProvenance.FromOrigin(new SourceLocation("test.asm", 1, 1));
        var labels = Enumerable.Range(1, branchCount).Select(i => $"..__B{i}").ToArray();
        return new PackLoweringSite(prov, baseAddr, targetAddr, "..__SKIP", labels);
    }

    [Fact]
    public void CpuOperandLiteral_DerivedProvenance_FailsClosedOnSatisfiesAndDistinguishesEquality()
    {
        var condition = new LiteralNotationCondition(10, 1, 1, false, false);
        var sourceZero = new CpuOperandLiteral(0, "0", 10, 1, false, false, CpuLiteralProvenance.SourceLiteral);
        var derivedZero = new CpuOperandLiteral(0, "0", 10, 1, false, false, CpuLiteralProvenance.Derived);

        Assert.Equal(CpuLiteralProvenance.Derived, default(CpuLiteralProvenance));
        Assert.True(sourceZero.IsValid);
        Assert.True(sourceZero.IsSourceLiteral);
        Assert.True(sourceZero.Satisfies(condition));

        Assert.True(derivedZero.IsValid);
        Assert.False(derivedZero.IsSourceLiteral);
        Assert.False(derivedZero.Satisfies(condition));

        Assert.NotEqual(sourceZero, derivedZero);
    }

    [Fact]
    public void PackEncoder_RejectsDerivedLiteral_EvenWhenTextIsPlainZero()
    {
        var pack = ShippedZ80.Value;
        var encoder = PackFixtures.Encoder();
        var derivedZero = new CpuOperandLiteral(0, "0", 10, 1, false, false, CpuLiteralProvenance.Derived);
        var node = new CpuInstructionNode(
            new InstructionReference("CP", 7),
            new[] { CpuOperand.LiteralOf(derivedZero) },
            "CP 0");
        var resolved = new CpuResolvedOperands(new[] { CpuResolvedOperand.Integer(0, derivedZero) });

        var pass1 = encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty);
        var pass2 = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(pass2.Diagnostics);
        Assert.Equal(2, pass1);
        Assert.Equal(new byte[] { 0xFE, 0x00 }, pass2.Bytes.ToArray());
    }

    [Fact]
    public void PackEncoder_SynthesisStep_FiresOptimizationForSourceLiteral_AndFailsClosedForDerivedOrFixed()
    {
        var pack = ShippedZ80.Value;
        var encoder = PackFixtures.Encoder();
        var parser = Z80SyntaxFixtures.Parser();

        // LD ($C000),0 -> LD#190 expands to LD#55 (A, outerOperand[1]) + LD#76 (outerOperand[0], A)
        var parsedSourceZero = parser.ParseStatement("($C000)=0", pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));
        Assert.True(parsedSourceZero.Success, string.Join("; ", parsedSourceZero.Diagnostics.Select(d => d.Message)));
        var sourceZeroLit = new CpuOperandLiteral(0, "0", 10, 1, false, false, CpuLiteralProvenance.SourceLiteral);
        var resolvedSourceZero = new CpuResolvedOperands(new[]
        {
            CpuResolvedOperand.Address(0xC000),
            CpuResolvedOperand.Integer(0, sourceZeroLit),
        });
        Assert.Equal(4, encoder.GetSizeBytes(parsedSourceZero.Node!, resolvedSourceZero, pack, CpuAssemblyState.Empty));
        var encodedSourceZero = encoder.Encode(parsedSourceZero.Node!, resolvedSourceZero, pack, CpuAssemblyState.Empty);
        Assert.Empty(encodedSourceZero.Diagnostics);
        Assert.Equal(new byte[] { 0xAF, 0x32, 0x00, 0xC0 }, encodedSourceZero.Bytes.ToArray());

        // Same instruction with Derived literal -> fail-closed (3E 00 32 00 C0)
        var derivedZeroLit = new CpuOperandLiteral(0, "0", 10, 1, false, false, CpuLiteralProvenance.Derived);
        var resolvedDerivedZero = new CpuResolvedOperands(new[]
        {
            CpuResolvedOperand.Address(0xC000),
            CpuResolvedOperand.Integer(0, derivedZeroLit),
        });
        Assert.Equal(5, encoder.GetSizeBytes(parsedSourceZero.Node!, resolvedDerivedZero, pack, CpuAssemblyState.Empty));
        var encodedDerivedZero = encoder.Encode(parsedSourceZero.Node!, resolvedDerivedZero, pack, CpuAssemblyState.Empty);
        Assert.Empty(encodedDerivedZero.Diagnostics);
        Assert.Equal(new byte[] { 0x3E, 0x00, 0x32, 0x00, 0xC0 }, encodedDerivedZero.Bytes.ToArray());

        // Same instruction with null literal (symbol / expression) -> fail-closed (3E 00 32 00 C0)
        var resolvedSymbolZero = new CpuResolvedOperands(new[]
        {
            CpuResolvedOperand.Address(0xC000),
            CpuResolvedOperand.Integer(0, null),
        });
        Assert.Equal(5, encoder.GetSizeBytes(parsedSourceZero.Node!, resolvedSymbolZero, pack, CpuAssemblyState.Empty));
        var encodedSymbolZero = encoder.Encode(parsedSourceZero.Node!, resolvedSymbolZero, pack, CpuAssemblyState.Empty);
        Assert.Empty(encodedSymbolZero.Diagnostics);
        Assert.Equal(new byte[] { 0x3E, 0x00, 0x32, 0x00, 0xC0 }, encodedSymbolZero.Bytes.ToArray());
    }

    [Fact]
    public void PackConditionLowering_SplitBytesAndNonLiteralZero_EmitDerivedProvenance()
    {
        var pack = ShippedZ80.Value;
        var lowering = PackFixtures.Lowering();

        // HL = $7800 -> ImmediateHighByte (0x78) and ImmediateLowByte (0x00) must both be Derived
        var hlCond = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("HL")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0x7800u)));
        var hlResult = lowering.Lower(hlCond, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010, branchCount: 2));
        Assert.Empty(hlResult.Diagnostics);
        Assert.Equal(CpuLiteralProvenance.Derived, hlResult.Steps[1].Operands[0].Literal!.Provenance);
        Assert.Equal(0x78u, hlResult.Steps[1].Operands[0].Literal!.Value);
        Assert.Equal(CpuLiteralProvenance.Derived, hlResult.Steps[4].Operands[0].Literal!.Provenance);
        Assert.Equal(0x00u, hlResult.Steps[4].Operands[0].Literal!.Value);

        // A = ZERO (number 0 with null literal) -> must NOT match ZeroLiteral rule and must emit Derived CP 0
        var aSymZero = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("A")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0u)));
        var aSymResult = lowering.Lower(aSymZero, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(aSymResult.Diagnostics);
        Assert.Equal("CP", aSymResult.Steps[0].Reference.Mnemonic);
        Assert.Equal(CpuLiteralProvenance.Derived, aSymResult.Steps[0].Operands[0].Literal!.Provenance);

        // Derived literal "0" passed into CpuConditionTerm must also fail closed on ZeroLiteral rule
        var derivedZero = new CpuOperandLiteral(0, "0", 10, 1, false, false, CpuLiteralProvenance.Derived);
        var cDerivedZero = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("C")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(0u, derivedZero)));
        var cDerivedResult = lowering.Lower(cDerivedZero, CpuBranchPolicy.Relative, pack, CpuAssemblyState.Empty, MakeSite(0x3000, 0x3010));
        Assert.Empty(cDerivedResult.Diagnostics);
        Assert.Equal(new[] { "LD", "CP", "JR" }, cDerivedResult.Steps.Select(s => s.Reference.Mnemonic).ToArray());
        Assert.Equal(CpuLiteralProvenance.Derived, cDerivedResult.Steps[1].Operands[0].Literal!.Provenance);
    }
}
