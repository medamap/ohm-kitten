using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class ExtendedNotationLoaderTests
{
    [Fact]
    public void ValidRuleResolvesIntoThePack()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions: new[] { PackFixtures.NopLike("ST") },
            extendedNotations: new[] { new ExtendedNotationRule("ST", ExtendedNotationSeparator.Equals) });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.Equal(
            new ExtendedNotationRule("ST", ExtendedNotationSeparator.Equals),
            Assert.Single(result.Resolved!.ExtendedNotations));
    }

    [Fact]
    public void RuleTargetingUnknownMnemonicIsRejected()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions: new[] { PackFixtures.NopLike("ST") },
            extendedNotations: new[] { new ExtendedNotationRule("MISSING", ExtendedNotationSeparator.Equals) });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Equal(
            "Extended notation '=' targets unknown mnemonic 'MISSING'.",
            diagnostic.Message);
    }

    [Fact]
    public void DuplicateSeparatorTargetPairIsRejected()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions: new[] { PackFixtures.NopLike("ST") },
            extendedNotations: new[]
            {
                new ExtendedNotationRule("ST", ExtendedNotationSeparator.Equals),
                new ExtendedNotationRule("st", ExtendedNotationSeparator.Equals),
            });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.All(result.Diagnostics, diagnostic =>
            Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value));
    }

    [Fact]
    public void SameTargetWithBothSeparatorsCoexists()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions: new[] { PackFixtures.NopLike("ST") },
            extendedNotations: new[]
            {
                new ExtendedNotationRule("ST", ExtendedNotationSeparator.Equals),
                new ExtendedNotationRule("ST", ExtendedNotationSeparator.Comma),
            });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.Equal(2, result.Resolved!.ExtendedNotations.Count);
    }

    [Fact]
    public void MalformedRuleIsRejected()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions: new[] { PackFixtures.NopLike("ST") },
            extendedNotations: new[] { new ExtendedNotationRule("  ", ExtendedNotationSeparator.Equals) });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.All(result.Diagnostics, diagnostic =>
            Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value));
    }

    [Fact]
    public void DerivedPackInheritsBaseRules()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions: new[] { PackFixtures.NopLike("ST") },
            extendedNotations: new[] { new ExtendedNotationRule("ST", ExtendedNotationSeparator.Equals) });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[] { DeltaItem.AddInstruction(PackFixtures.NopLike("EXTRA")) });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        Assert.Equal(
            new ExtendedNotationRule("ST", ExtendedNotationSeparator.Equals),
            Assert.Single(result.Resolved!.ExtendedNotations));
    }

    [Fact]
    public void DerivedPackCannotCarryOwnRules()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions: new[] { PackFixtures.NopLike("ST") });
        var definingDerived = new CpuPack(
            new CpuPackId("derived"),
            CpuPackFormatVersion.Current,
            new CpuPackId("base"),
            new CpuSubsetId("derived-subset"),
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
            new[] { new ExtendedNotationRule("ST", ExtendedNotationSeparator.Equals) },
            Array.Empty<DeltaItem>(),
            PackVerificationKit.Empty);

        var result = PackFixtures.Loader().Resolve(definingDerived, new[] { root });

        Assert.False(result.Success);
        Assert.All(result.Diagnostics, diagnostic =>
            Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value));
    }
}
