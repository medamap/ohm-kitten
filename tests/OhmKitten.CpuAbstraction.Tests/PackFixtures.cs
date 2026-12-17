using Microsoft.Extensions.DependencyInjection;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>Minimal pack-building helpers shared by loader, verifier, and expressiveness tests.</summary>
internal static class PackFixtures
{
    internal static ICpuPackLoader Loader()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddCpuAbstraction();
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ICpuPackLoader>();
    }

    internal static IPackVerifier Verifier()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddCpuAbstraction();
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IPackVerifier>();
    }

    internal static IPackEncoder Encoder()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddCpuAbstraction();
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IPackEncoder>();
    }

    internal static IPackConditionLowering Lowering()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddCpuAbstraction();
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IPackConditionLowering>();
    }

    internal static AddressModel Address16() =>
        new(16, 8, PackEndianness.LittleEndian);

    internal static EncodingRule SingleByteRule(byte opcode) =>
        new(new[]
        {
            new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(opcode)) }, null),
        });

    /// <summary>The canonical rule of synthetic definitions (kk OHM-0021): no words, never interpreted, only expanded.</summary>
    internal static EncodingRule EmptyRule() => new(Array.Empty<EncodingWord>());

    internal static InstructionDefinition NopLike(string mnemonic, params CpuSubsetId[] subsets) =>
        new(
            mnemonic,
            Array.Empty<OperandPattern>(),
            SingleByteRule(0x00),
            null,
            subsets,
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    internal static CpuPack RootPack(
        string packId,
        string ownSubset,
        IReadOnlyList<InstructionDefinition>? instructions = null,
        IReadOnlyList<RegisterDefinition>? registers = null,
        IReadOnlyList<AddressingModeDefinition>? modes = null,
        IReadOnlyList<CpuSubsetId>? subsets = null,
        IReadOnlyList<AssemblerStateVariable>? stateVariables = null,
        IReadOnlyList<StateTransition>? transitions = null,
        IReadOnlyList<NotationOptimizationRule>? optimizationRules = null,
        IReadOnlyList<BranchRangeRule>? branchRules = null,
        IReadOnlyList<ConditionLoweringRule>? loweringRules = null,
        IReadOnlyList<CpuDiagnosticDefinition>? diagnostics = null,
        IReadOnlyList<DialectMapping>? mappings = null,
        IReadOnlyList<ExtendedNotationRule>? extendedNotations = null,
        PackVerificationKit? kit = null,
        AddressModel? addressModel = null) =>
        new(
            new CpuPackId(packId),
            CpuPackFormatVersion.Current,
            null,
            new CpuSubsetId(ownSubset),
            addressModel ?? Address16(),
            registers ?? Array.Empty<RegisterDefinition>(),
            Array.Empty<ConditionCodeDefinition>(),
            subsets ?? Array.Empty<CpuSubsetId>(),
            modes ?? Array.Empty<AddressingModeDefinition>(),
            instructions ?? Array.Empty<InstructionDefinition>(),
            stateVariables ?? Array.Empty<AssemblerStateVariable>(),
            transitions ?? Array.Empty<StateTransition>(),
            optimizationRules ?? Array.Empty<NotationOptimizationRule>(),
            branchRules ?? Array.Empty<BranchRangeRule>(),
            loweringRules ?? Array.Empty<ConditionLoweringRule>(),
            diagnostics ?? Array.Empty<CpuDiagnosticDefinition>(),
            mappings ?? Array.Empty<DialectMapping>(),
            extendedNotations ?? Array.Empty<ExtendedNotationRule>(),
            Array.Empty<DeltaItem>(),
            kit ?? PackVerificationKit.Empty);

    internal static CpuPack DerivedPack(
        string packId,
        string basePackId,
        string ownSubset,
        IReadOnlyList<DeltaItem> delta,
        PackVerificationKit? kit = null) =>
        new(
            new CpuPackId(packId),
            CpuPackFormatVersion.Current,
            new CpuPackId(basePackId),
            new CpuSubsetId(ownSubset),
            null,
            Array.Empty<RegisterDefinition>(),
            Array.Empty<ConditionCodeDefinition>(),
            Array.Empty<CpuSubsetId>(),
            Array.Empty<AddressingModeDefinition>(),
            Array.Empty<InstructionDefinition>(),
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            delta,
            kit ?? PackVerificationKit.Empty);
}
