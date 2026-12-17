using System.Text.Json;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class SynthesisHarvestAndOptimizationTests
{
    private static string RepoFile(params string[] segments)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(new[] { dir.FullName }.Concat(segments).ToArray());
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException($"Could not locate {Path.Combine(segments)} from test output directory.");
    }

    private static ResolvedCpuPack LoadShippedZ80Pack()
    {
        var json = File.ReadAllText(RepoFile("packs", "z80", "z80.pack.json"));
        var pack = new CpuPackJsonReader().Read(json);
        var loaded = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(loaded.Success, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        return loaded.Resolved!;
    }

    [Fact]
    public void AllSyntheticDefinitionsInPack_UseRecursiveStepsAndZeroLiteralEncoding()
    {
        var pack = LoadShippedZ80Pack();
        var synthetics = pack.Instructions.Where(i => i.Expansion is not null).ToList();

        Assert.Equal(47, synthetics.Count);
        foreach (var inst in synthetics)
        {
            Assert.Empty(inst.Encoding.Words);
            Assert.NotNull(inst.Expansion);
            Assert.NotEmpty(inst.Expansion!.Steps);
            Assert.True(
                inst.Confidence is EvidenceConfidence.Documented or EvidenceConfidence.Corroborated,
                $"Synthetic instruction {inst.Mnemonic} must not be Unverified.");
            Assert.False(string.IsNullOrWhiteSpace(inst.EvidenceSource));
        }
    }

    [Theory]
    [InlineData("LD ($4000),HL,$1234", 2, "LD")]
    [InlineData("($4000)=HL=$1234", 2, "LD")]
    [InlineData("($4000)=BC=($5000)", 2, "LD")]
    [InlineData("LD ($4000),DE,$1234", 2, "LD")]
    [InlineData("($4000)=IX=$1234", 2, "LD")]
    [InlineData("($4000)=IY=$1234", 2, "LD")]
    public void ChainedThreeOperandAssignments_ParseIntoTwoOrderedNodes(string statement, int expectedNodes, string expectedMnemonic)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));

        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(expectedNodes, parsed.Nodes.Count);
        Assert.All(parsed.Nodes, n => Assert.Equal(expectedMnemonic, n.Reference.Mnemonic));
        // First node loads pivot <- op3, second node loads op1 <- pivot
        Assert.Equal(parsed.Nodes[0].Operands[0].Text, parsed.Nodes[1].Operands[1].Text);
    }

    [Theory]
    [InlineData("LD ($4000),A,0")]
    [InlineData("($4000)=A=0")]
    [InlineData("LD ($4000),B,1")]
    [InlineData("($4000)=SP=$1234")]
    public void ChainedThreeOperandWithNonPivotRegister_FailsClosed(string statement)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));

        Assert.False(parsed.Success);
        Assert.NotEmpty(parsed.Diagnostics);
    }

    [Theory]
    [InlineData("LD A,0", new byte[] { 0xAF })]
    [InlineData("LD A,00H", new byte[] { 0x3E, 0x00 })]
    [InlineData("LD A,$00", new byte[] { 0x3E, 0x00 })]
    [InlineData("CP A,0", new byte[] { 0xB7 })]
    [InlineData("CP 0", new byte[] { 0xB7 })]
    [InlineData("CP A,00H", new byte[] { 0xFE, 0x00 })]
    [InlineData("CP $00", new byte[] { 0xFE, 0x00 })]
    [InlineData("CP B,0", new byte[] { 0x04, 0x05 })]
    [InlineData("CP B,00H", new byte[] { 0x78, 0xFE, 0x00 })]
    [InlineData("CP (HL),0", new byte[] { 0x34, 0x35 })]
    [InlineData("CP (HL),$00", new byte[] { 0x7E, 0xFE, 0x00 })]
    [InlineData("CP (IX+2),0", new byte[] { 0xDD, 0x34, 0x02, 0xDD, 0x35, 0x02 })]
    [InlineData("CP (IX+2),00H", new byte[] { 0xDD, 0x7E, 0x02, 0xFE, 0x00 })]
    [InlineData("CP IXH,0", new byte[] { 0xDD, 0x24, 0xDD, 0x25 })]
    [InlineData("CP IXH,00H", new byte[] { 0xDD, 0x7C, 0xFE, 0x00 })]
    public void DocumentedOptimizationRules_RespectLiteralNotationAndPass1Pass2SizeAgreement(string statement, byte[] expected)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();
        var encoder = PackFixtures.Encoder();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));
        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        var node = parsed.Node!;

        var resolved = ResolveSimpleOperands(pack, node);
        var pass1Size = encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty);
        var pass2 = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(pass2.Diagnostics);
        Assert.Equal(expected.Length, pass1Size);
        Assert.Equal(expected, pass2.Bytes.ToArray());
    }

    [Theory]
    [InlineData("ADD BC,BC", new byte[] { 0xCB, 0x21, 0xCB, 0x10 })]
    [InlineData("ADD DE,BC", new byte[] { 0xEB, 0x09, 0xEB })]
    [InlineData("ADD DE,DE", new byte[] { 0xCB, 0x23, 0xCB, 0x12 })]
    [InlineData("ADD DE,HL", new byte[] { 0xEB, 0x19, 0xEB })]
    [InlineData("ADC BC,BC", new byte[] { 0xCB, 0x11, 0xCB, 0x10 })]
    [InlineData("ADC DE,BC", new byte[] { 0xEB, 0xED, 0x4A, 0xEB })]
    [InlineData("ADC DE,DE", new byte[] { 0xCB, 0x13, 0xCB, 0x12 })]
    [InlineData("ADC DE,HL", new byte[] { 0xEB, 0xED, 0x5A, 0xEB })]
    [InlineData("SBC DE,BC", new byte[] { 0xEB, 0xED, 0x42, 0xEB })]
    [InlineData("SBC DE,DE", new byte[] { 0xEB, 0xED, 0x62, 0xEB })]
    [InlineData("SBC DE,HL", new byte[] { 0xEB, 0xED, 0x52, 0xEB })]
    [InlineData("SUB HL,BC", new byte[] { 0xB7, 0xED, 0x42 })]
    [InlineData("SUB BC,DE", new byte[] { 0x79, 0x93, 0x4F, 0x78, 0x9A, 0x47 })]
    [InlineData("LD BC,HL", new byte[] { 0x44, 0x4D })]
    [InlineData("LD HL,BC", new byte[] { 0x60, 0x69 })]
    [InlineData("LD BC,DE", new byte[] { 0x42, 0x4B })]
    [InlineData("LD L,(DE)", new byte[] { 0x1A, 0x6F })]
    [InlineData("LD H,(DE)", new byte[] { 0x1A, 0x67 })]
    [InlineData("LD (DE),42H", new byte[] { 0x3E, 0x42, 0x12 })]
    [InlineData("LD ($3B95),01H", new byte[] { 0x3E, 0x01, 0x32, 0x95, 0x3B })]
    [InlineData("LD ($50A9),B", new byte[] { 0x78, 0x32, 0xA9, 0x50 })]
    [InlineData("LD ($623B),D", new byte[] { 0x7A, 0x32, 0x3B, 0x62 })]
    [InlineData("LD ($565C),E", new byte[] { 0x7B, 0x32, 0x5C, 0x56 })]
    [InlineData("LD C,($623B)", new byte[] { 0x3A, 0x3B, 0x62, 0x4F })]
    [InlineData("LD (HL),($6662)", new byte[] { 0x3A, 0x62, 0x66, 0x77 })]
    [InlineData("ADD L,A", new byte[] { 0x85, 0x6F })]
    [InlineData("ADD E,A", new byte[] { 0x83, 0x5F })]
    [InlineData("OR C,A", new byte[] { 0xB1, 0x4F })]
    [InlineData("AND C,A", new byte[] { 0xA1, 0x4F })]
    [InlineData("ADD C,06H", new byte[] { 0x79, 0xC6, 0x06, 0x4F })]
    [InlineData("SUB C,06H", new byte[] { 0x79, 0xD6, 0x06, 0x4F })]
    [InlineData("ADD E,C", new byte[] { 0x7B, 0x81, 0x5F })]
    [InlineData("XOR C,01H", new byte[] { 0x79, 0xEE, 0x01, 0x4F })]
    [InlineData("EX B,C", new byte[] { 0x78, 0x41, 0x4F })]
    [InlineData("EX HL,(SP)", new byte[] { 0xE3 })]
    [InlineData("EX IX,(SP)", new byte[] { 0xDD, 0xE3 })]
    [InlineData("EX IY,(SP)", new byte[] { 0xFD, 0xE3 })]
    public void Procedure1CorroboratedSynthesesAndHandoffs_EncodeExactlyMatchingPublicObj(string statement, byte[] expected)
    {
        var pack = LoadShippedZ80Pack();
        var parser = Z80SyntaxFixtures.Parser();
        var encoder = PackFixtures.Encoder();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, new PackStatementParserOptions(false));
        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        var node = parsed.Node!;

        var resolved = ResolveSimpleOperands(pack, node);
        var pass1Size = encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty);
        var pass2 = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(pass2.Diagnostics);
        Assert.Equal(expected.Length, pass1Size);
        Assert.Equal(expected, pass2.Bytes.ToArray());
    }

    [Fact]
    public void HandoffStatusCheck_PvIsDocumentedAndInOutUndocumentedRemainUnverified()
    {
        var pack = LoadShippedZ80Pack();

        var pvInstructions = pack.Instructions
            .Where(i => i.Operands.Any(o => o.FixedCondition == "PV"))
            .ToList();
        Assert.Equal(3, pvInstructions.Count);
        Assert.All(pvInstructions, i => Assert.Equal(EvidenceConfidence.Documented, i.Confidence));

        var inC = pack.Instructions.Where(i => i.Mnemonic == "IN" && i.Operands.Count == 1).ToList();
        Assert.Equal(2, inC.Count);
        Assert.All(inC, i => Assert.Equal(EvidenceConfidence.Unverified, i.Confidence));

        var outC0 = pack.Instructions.Where(i => i.Mnemonic == "OUT" && i.Operands.Any(o => o.FixedValue == 0)).ToList();
        Assert.Equal(2, outC0.Count);
        Assert.All(outC0, i => Assert.Equal(EvidenceConfidence.Unverified, i.Confidence));
    }

    private static CpuResolvedOperands ResolveSimpleOperands(ResolvedCpuPack pack, CpuInstructionNode node)
    {
        var list = new CpuResolvedOperand[node.Operands.Count];
        for (var i = 0; i < node.Operands.Count; i++)
        {
            var op = node.Operands[i];
            if (op.Kind == CpuOperandKind.Register)
            {
                Assert.True(pack.TryFindRegister(op.Text!, out var reg) && reg is not null);
                list[i] = CpuResolvedOperand.RegisterCode((uint)reg!.Code);
            }
            else if (op.Kind == CpuOperandKind.Condition)
            {
                var cond = pack.ConditionCodes.First(c => string.Equals(c.Name, op.Text, StringComparison.OrdinalIgnoreCase));
                list[i] = CpuResolvedOperand.ConditionCode((uint)cond.Code);
            }
            else if (op.Kind == CpuOperandKind.Literal)
            {
                list[i] = CpuResolvedOperand.Integer(op.Literal!.Value, op.Literal);
            }
            else
            {
                // Indirect forms: (DE), (HL), (SP), ($xxxx), (IX+2)
                var text = (op.Text ?? string.Empty).Trim();
                if (text.StartsWith('(') && text.EndsWith(')'))
                {
                    var inner = text[1..^1].Trim();
                    if (pack.TryFindRegister(inner, out var indReg) && indReg is not null)
                    {
                        list[i] = CpuResolvedOperand.RegisterCode((uint)indReg.Code);
                        continue;
                    }

                    if (inner.StartsWith("IX+", StringComparison.OrdinalIgnoreCase)
                        || inner.StartsWith("IY+", StringComparison.OrdinalIgnoreCase))
                    {
                        var disp = uint.Parse(inner[3..], System.Globalization.CultureInfo.InvariantCulture);
                        list[i] = CpuResolvedOperand.Address(disp);
                        continue;
                    }

                    if (inner.StartsWith('$'))
                    {
                        var addr = Convert.ToUInt32(inner[1..], 16);
                        list[i] = CpuResolvedOperand.Address(addr);
                        continue;
                    }
                }

                throw new InvalidOperationException($"Unsupported test operand text: '{op.Text}' ({op.Kind})");
            }
        }

        return new CpuResolvedOperands(list);
    }
}
