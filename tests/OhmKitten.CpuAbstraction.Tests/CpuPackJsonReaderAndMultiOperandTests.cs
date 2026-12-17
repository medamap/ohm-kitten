using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class CpuPackJsonReaderAndMultiOperandTests
{
    private static string ShippedZ80PackPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "packs", "z80", "z80.pack.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate packs/z80/z80.pack.json from test output directory.");
    }

    private static ResolvedCpuPack LoadShippedZ80Pack()
    {
        var json = File.ReadAllText(ShippedZ80PackPath());
        var reader = new CpuPackJsonReader();
        var pack = reader.Read(json);
        var loaded = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(loaded.Success, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        return loaded.Resolved!;
    }

    [Fact]
    public void ShippedZ80Pack_LoadsAndResolvesCleanlyWithFullEvidenceMetadata()
    {
        var pack = LoadShippedZ80Pack();

        Assert.Equal(new CpuPackId("Z80"), pack.PackId);
        Assert.Equal(new CpuSubsetId("z80"), pack.OwnSubset);
        Assert.Equal(781, pack.Instructions.Count);
        Assert.Equal(47, pack.Instructions.Count(i => i.Expansion is not null));
        Assert.Equal(16, pack.OptimizationRules.Count);
        Assert.Single(pack.ChainedThreeOperandRules);
        Assert.True(pack.VerificationKit.Cases.Count >= 50);

        // Every instruction must have a non-empty evidence citation
        foreach (var inst in pack.Instructions)
        {
            Assert.False(string.IsNullOrWhiteSpace(inst.EvidenceSource), $"Missing EvidenceSource on {inst.Mnemonic}");
        }

        // Verify all three confidence tiers are represented as designed
        Assert.Contains(pack.Instructions, i => i.Confidence == EvidenceConfidence.Corroborated);
        Assert.Contains(pack.Instructions, i => i.Confidence == EvidenceConfidence.Documented);
        Assert.Contains(pack.Instructions, i => i.Confidence == EvidenceConfidence.Unverified);

        // Undocumented Z80 instructions (SLL, IXH/IXL/IYH/IYL) must be classified EmpiricallyStable
        Assert.All(
            pack.Instructions.Where(i => i.Mnemonic == "SLL"),
            i => Assert.Equal(InstructionStatus.EmpiricallyStable, i.Status));
        Assert.Contains(
            pack.Instructions,
            i => i.Mnemonic == "LD"
                && i.Operands.Any(o => o.FixedRegister == "IXH")
                && i.Status == InstructionStatus.EmpiricallyStable);
    }

    [Theory]
    [InlineData("PUSH AF/DE", 2, "PUSH")]
    [InlineData("PUSH AF,DE", 2, "PUSH")]
    [InlineData("PUSH AF/BC/DE", 3, "PUSH")]
    [InlineData("POP DE/BC/AF", 3, "POP")]
    [InlineData("INC HL/HL/DE", 3, "INC")]
    [InlineData("DEC A,B,(HL)", 3, "DEC")]
    [InlineData("INC (IX+4/2)/(IY-1)", 2, "INC")]
    public void MultiOperandStatements_ParseIntoOrderedInstructionNodes(string statement, int expectedCount, string expectedMnemonic)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));

        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(expectedCount, parsed.Nodes.Count);
        Assert.All(parsed.Nodes, n => Assert.Equal(expectedMnemonic, n.Reference.Mnemonic));
    }

    [Theory]
    [InlineData("PUSH AF/")]
    [InlineData("INC /HL")]
    [InlineData("PUSH AF,,DE")]
    [InlineData("PUSH AF/ZZ")]
    public void InvalidMultiOperandStatements_FailClosed(string statement)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));

        Assert.False(parsed.Success);
        Assert.NotEmpty(parsed.Diagnostics);
    }

    [Fact]
    public void NonMultiOperandMnemonic_DoesNotSplitDivisionOperatorInExpression()
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();

        var parsed = parser.ParseStatement("LD A,10/2", pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));

        Assert.True(parsed.Success);
        Assert.Single(parsed.Nodes);
        Assert.Equal("10/2", parsed.Node!.Operands[1].Text);
    }

    [Theory]
    [InlineData("IM 0", new byte[] { 0xED, 0x46 })]
    [InlineData("IM 1", new byte[] { 0xED, 0x56 })]
    [InlineData("IM 2", new byte[] { 0xED, 0x5E })]
    [InlineData("RST 00H", new byte[] { 0xC7 })]
    [InlineData("RST 08H", new byte[] { 0xCF })]
    [InlineData("RST 38H", new byte[] { 0xFF })]
    [InlineData("EX AF,AF'", new byte[] { 0x08 })]
    [InlineData("EX AF',AF", new byte[] { 0x08 })]
    [InlineData("EX DE,HL", new byte[] { 0xEB })]
    [InlineData("EX HL,DE", new byte[] { 0xEB })]
    [InlineData("OUT (C),0", new byte[] { 0xED, 0x71 })]
    [InlineData("OUT (BC),0", new byte[] { 0xED, 0x71 })]
    public void FixedValueAndPrimeRegisterForms_ParseAndEncodeExactly(string statement, byte[] expected)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();
        var encoder = PackFixtures.Encoder();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));
        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));

        var resolved = new CpuResolvedOperand[parsed.Node!.Operands.Count];
        for (var i = 0; i < resolved.Length; i++)
        {
            var op = parsed.Node.Operands[i];
            resolved[i] = op.Kind == CpuOperandKind.Literal
                ? CpuResolvedOperand.Integer(op.Literal!.Value, op.Literal)
                : CpuResolvedOperand.RegisterCode(0);
        }

        var encoded = encoder.Encode(parsed.Node, new CpuResolvedOperands(resolved), pack, CpuAssemblyState.Empty);
        Assert.Empty(encoded.Diagnostics);
        Assert.Equal(expected, encoded.Bytes.ToArray());
    }

    [Theory]
    [InlineData("IM 3")]
    [InlineData("RST 05H")]
    [InlineData("JR PO,0")]
    [InlineData("OUT (C),1")]
    public void InvalidFixedValueOrUnsupportedCondition_FailsClosed(string statement)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));

        Assert.False(parsed.Success);
        Assert.NotEmpty(parsed.Diagnostics);
    }
}
