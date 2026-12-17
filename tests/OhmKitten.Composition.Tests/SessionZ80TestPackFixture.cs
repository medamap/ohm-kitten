using Microsoft.Extensions.DependencyInjection;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.Composition.Tests;

/// <summary>
/// Minimal evidence-backed Z80 pack fixture for session integration tests.
/// Product code in AssemblerCore and Composition never hardcodes Z80 specifics (addendum §2.2).
/// </summary>
internal static class SessionZ80TestPackFixture
{
    public static ResolvedCpuPack BuildZ80Pack()
    {
        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        var loader = services.BuildServiceProvider().GetRequiredService<ICpuPackLoader>();

        var pack = new CpuPack(
            packId: new CpuPackId("Z80"),
            formatVersion: CpuPackFormatVersion.Current,
            basePackId: null,
            ownSubset: new CpuSubsetId("z80"),
            addressModel: new AddressModel(16, 8, PackEndianness.LittleEndian),
            registers: new[]
            {
                new RegisterDefinition("A", 8, Array.Empty<string>(), 7),
                new RegisterDefinition("B", 8, Array.Empty<string>(), 0),
                new RegisterDefinition("C", 8, Array.Empty<string>(), 1),
                new RegisterDefinition("BC", 16, Array.Empty<string>(), 0),
                new RegisterDefinition("DE", 16, Array.Empty<string>(), 1),
                new RegisterDefinition("HL", 16, Array.Empty<string>(), 2)
            },
            conditionCodes: new[]
            {
                new ConditionCodeDefinition("NZ", 0),
                new ConditionCodeDefinition("Z", 1),
                new ConditionCodeDefinition("NC", 2),
                new ConditionCodeDefinition("C", 3)
            },
            subsets: new[] { new CpuSubsetId("z80") },
            addressingModes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Reg16", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Imm16", CpuOperandValueKind.Address, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition)
            },
            instructions: new[]
            {
                // LD A,n -> 3E n (pattern index 0)
                new InstructionDefinition(
                    "LD",
                    new[]
                    {
                        new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A"),
                        new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null)
                    },
                    new EncodingRule(new[]
                    {
                        ByteWord("opcode", FieldValueSource.Fixed(0x3E)),
                        ByteWord("n", FieldValueSource.FromOperand(1))
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                // LD BC,nn -> 01 nn (pattern index 1)
                new InstructionDefinition(
                    "LD",
                    new[]
                    {
                        new OperandPattern("Reg16", CpuOperandValueKind.Register, 16, "BC"),
                        new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null)
                    },
                    new EncodingRule(new[]
                    {
                        ByteWord("opcode", FieldValueSource.Fixed(0x01)),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(1)) }, null)
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Corroborated,
                    null),
                // LD HL,nn -> 21 nn (pattern index 2)
                new InstructionDefinition(
                    "LD",
                    new[]
                    {
                        new OperandPattern("Reg16", CpuOperandValueKind.Register, 16, "HL"),
                        new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null)
                    },
                    new EncodingRule(new[]
                    {
                        ByteWord("opcode", FieldValueSource.Fixed(0x21)),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(1)) }, null)
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                // JP nn -> C3 nn
                new InstructionDefinition(
                    "JP",
                    new[] { new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null) },
                    new EncodingRule(new[]
                    {
                        ByteWord("opcode", FieldValueSource.Fixed(0xC3)),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(0)) }, null)
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                // CALL nn -> CD nn
                new InstructionDefinition(
                    "CALL",
                    new[] { new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null) },
                    new EncodingRule(new[]
                    {
                        ByteWord("opcode", FieldValueSource.Fixed(0xCD)),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(0)) }, null)
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                // XOR A -> AF
                new InstructionDefinition(
                    "XOR",
                    new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A") },
                    new EncodingRule(new[] { ByteWord("opcode", FieldValueSource.Fixed(0xAF)) }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                // RET -> C9
                new InstructionDefinition(
                    "RET",
                    Array.Empty<OperandPattern>(),
                    new EncodingRule(new[] { ByteWord("opcode", FieldValueSource.Fixed(0xC9)) }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                // NOP -> 00
                new InstructionDefinition(
                    "NOP",
                    Array.Empty<OperandPattern>(),
                    new EncodingRule(new[] { ByteWord("opcode", FieldValueSource.Fixed(0x00)) }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null)
            },
            stateVariables: Array.Empty<AssemblerStateVariable>(),
            stateTransitions: Array.Empty<StateTransition>(),
            optimizationRules: new[]
            {
                // Design v1.0 §0/§1.1/§5.4: LD A,0 (decimal 0) -> XOR A (AFh); LD A,00H stays 3E 00
                new NotationOptimizationRule(
                    "LdA0ToXorA",
                    new InstructionReference("LD", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("XOR", 0))
            },
            branchRules: Array.Empty<BranchRangeRule>(),
            loweringRules: Array.Empty<ConditionLoweringRule>(),
            diagnostics: Array.Empty<CpuDiagnosticDefinition>(),
            dialectMappings: Array.Empty<DialectMapping>(),
            extendedNotations: Array.Empty<ExtendedNotationRule>(),
            delta: Array.Empty<DeltaItem>(),
            verificationKit: new PackVerificationKit(Array.Empty<PackConformanceCase>()));

        var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());
        if (!resolved.Success || resolved.Resolved is null)
        {
            throw new InvalidOperationException("Test Z80 pack failed to resolve: " + string.Join("; ", resolved.Diagnostics.Select(d => d.Message)));
        }

        return resolved.Resolved;
    }

    private static EncodingWord ByteWord(string name, FieldValueSource source) =>
        new(8, new[] { new EncodingField(name, 8, 0, source) }, null);
}
