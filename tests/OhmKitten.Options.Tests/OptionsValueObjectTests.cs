using OhmKitten.Common.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Options.Tests;

public sealed class OptionsValueObjectTests
{
    public static IEnumerable<object[]> SwitchAliases =>
    [
        [AssemblerSwitch.ListAddressesWithoutObject, 'A'],
        [AssemblerSwitch.StopBatchOnError, 'B'],
        [AssemblerSwitch.ColonAsDataSeparator, 'C'],
        [AssemblerSwitch.AllowLowerCaseMnemonics, 'K'],
        [AssemblerSwitch.CheckUndefinedInLabelDefinitions, 'L'],
        [AssemblerSwitch.AllowMultiStatement, 'M'],
        [AssemblerSwitch.SaveObjectPerFileInSplitAssembly, 'S'],
        [AssemblerSwitch.ExpandTabsInListing, 'T'],
        [AssemblerSwitch.MultiplicativePrecedence, 'Y'],
        [AssemblerSwitch.ListInPass1, '1'],
        [AssemblerSwitch.ConfirmBeforeSave, '?'],
        [AssemblerSwitch.AllowPercentLeadingSymbols, '%']
    ];

    [Fact]
    public void AssembleOptionsUsesDocumentedDefaultsAndLeavesSwitchesAndQ6Unspecified()
    {
        var options = new AssembleOptions();

        Assert.Equal(CpuId.Z80, options.Cpu);
        Assert.Equal(TextEncoding.Utf8, options.SourceTextEncoding);
        Assert.Equal(TextEncoding.ShiftJis, options.StringLiteralEncoding);
        Assert.Null(options.NoResponsePolicy);

        foreach (var assemblerSwitch in Enum.GetValues<AssemblerSwitch>())
        {
            Assert.Null(options.GetSwitchOverride(assemblerSwitch));
        }
    }

    [Fact]
    public void AssembleOptionsRetainsExplicitSwitchOverridesIncludingFalse()
    {
        var options = new AssembleOptions
        {
            ListAddressesWithoutObject = true,
            StopBatchOnError = false,
            MultiplicativePrecedence = true,
            NoResponsePolicy = InteractiveNoResponsePolicy.ThrowException
        };

        Assert.True(options.GetSwitchOverride(AssemblerSwitch.ListAddressesWithoutObject));
        Assert.False(options.GetSwitchOverride(AssemblerSwitch.StopBatchOnError));
        Assert.True(options.GetSwitchOverride(AssemblerSwitch.MultiplicativePrecedence));
        Assert.Equal(InteractiveNoResponsePolicy.ThrowException, options.NoResponsePolicy);
    }

    [Fact]
    public void EverySwitchPreservesBothExplicitBooleanOverrides()
    {
        var enabled = new AssembleOptions
        {
            ListAddressesWithoutObject = true,
            StopBatchOnError = true,
            ColonAsDataSeparator = true,
            AllowLowerCaseMnemonics = true,
            CheckUndefinedInLabelDefinitions = true,
            AllowMultiStatement = true,
            SaveObjectPerFileInSplitAssembly = true,
            ExpandTabsInListing = true,
            MultiplicativePrecedence = true,
            ListInPass1 = true,
            ConfirmBeforeSave = true,
            AllowPercentLeadingSymbols = true
        };
        var disabled = new AssembleOptions
        {
            ListAddressesWithoutObject = false,
            StopBatchOnError = false,
            ColonAsDataSeparator = false,
            AllowLowerCaseMnemonics = false,
            CheckUndefinedInLabelDefinitions = false,
            AllowMultiStatement = false,
            SaveObjectPerFileInSplitAssembly = false,
            ExpandTabsInListing = false,
            MultiplicativePrecedence = false,
            ListInPass1 = false,
            ConfirmBeforeSave = false,
            AllowPercentLeadingSymbols = false
        };

        foreach (var assemblerSwitch in Enum.GetValues<AssemblerSwitch>())
        {
            Assert.True(enabled.GetSwitchOverride(assemblerSwitch));
            Assert.False(disabled.GetSwitchOverride(assemblerSwitch));
        }
    }

    [Fact]
    public void CpuEncodingAndAssembleOptionsUseValueEquality()
    {
        Assert.Equal(CpuId.Z80, new CpuId("z80"));
        Assert.Equal(TextEncoding.ShiftJis, new TextEncoding(932));

        var options = new AssembleOptions { ListAddressesWithoutObject = false };
        Assert.Equal(options, new AssembleOptions { ListAddressesWithoutObject = false });
        Assert.NotEqual(options, options with { ListAddressesWithoutObject = true });
    }

    [Theory]
    [MemberData(nameof(SwitchAliases))]
    public void TypedSwitchAliasesRoundTrip(AssemblerSwitch expectedSwitch, char sourceCharacter)
    {
        Assert.Equal(sourceCharacter, AssemblerSwitchAliases.ToSourceCharacter(expectedSwitch));
        Assert.True(AssemblerSwitchAliases.TryFromSourceCharacter(sourceCharacter, out var actualSwitch));
        Assert.Equal(expectedSwitch, actualSwitch);
    }

    [Theory]
    [InlineData('a')]
    [InlineData('Z')]
    [InlineData('0')]
    [InlineData('&')]
    public void UnsupportedSwitchAliasesAreRejected(char sourceCharacter)
    {
        Assert.False(AssemblerSwitchAliases.TryFromSourceCharacter(sourceCharacter, out _));
    }

    [Fact]
    public void UnknownTypedSwitchIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AssemblerSwitchAliases.ToSourceCharacter((AssemblerSwitch)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AssembleOptions().GetSwitchOverride((AssemblerSwitch)999));
    }

    [Fact]
    public void InvalidCpuIdsAndEncodingValuesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new CpuId("  "));
        Assert.Throws<ArgumentException>(() => new AssembleOptions { Cpu = default });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextEncoding(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextEncoding(-1));
        Assert.Throws<ArgumentException>(() => new AssembleOptions { SourceTextEncoding = default });
        Assert.Throws<ArgumentException>(() => new AssembleOptions { StringLiteralEncoding = default });
    }

    [Fact]
    public void InvalidNoResponsePolicyIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AssembleOptions
        {
            NoResponsePolicy = (InteractiveNoResponsePolicy)99
        });
    }

    [Theory]
    [InlineData('a', LinkMode.IgnoreSingleOrg)]
    [InlineData('b', LinkMode.SingleOrgBase)]
    [InlineData('c', LinkMode.RespectAllOrg)]
    [InlineData('d', LinkMode.IgnoreAllOrg)]
    public void LinkModeCodesRoundTrip(char code, LinkMode expectedMode)
    {
        Assert.Equal(code, LinkModeCodes.ToCode(expectedMode));
        Assert.True(LinkModeCodes.TryFromCode(code, out var actualMode));
        Assert.Equal(expectedMode, actualMode);
    }

    [Fact]
    public void UnsupportedLinkModeCodesAndValuesAreRejected()
    {
        Assert.False(LinkModeCodes.TryFromCode('x', out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => LinkModeCodes.ToCode((LinkMode)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LinkOptions((LinkMode)99));
    }

    [Fact]
    public void SingleOrgBaseRequiresAFirstSource()
    {
        Assert.Throws<ArgumentException>(() => new LinkOptions(LinkMode.SingleOrgBase));
        Assert.Throws<ArgumentException>(() => new LinkOptions(LinkMode.SingleOrgBase, firstSourceName: "  "));

        var options = new LinkOptions(
            LinkMode.SingleOrgBase,
            firstSourceName: "main",
            concatenationOrder: ["main", "library"]);

        Assert.Equal("main", options.FirstSourceName);
        Assert.Equal(new[] { "main", "library" }, options.ConcatenationOrder);
    }

    [Fact]
    public void IgnoreAllOrgRequiresExactlyOneEntryLabelOrAddress()
    {
        Assert.Throws<ArgumentException>(() => new LinkOptions(LinkMode.IgnoreAllOrg));
        Assert.Throws<ArgumentException>(() => new LinkOptions(
            LinkMode.IgnoreAllOrg,
            entryLabel: "START",
            entryAddress: new Address(0x1000)));
        Assert.Throws<ArgumentException>(() => new LinkOptions(LinkMode.IgnoreAllOrg, entryLabel: "  "));

        var byLabel = new LinkOptions(LinkMode.IgnoreAllOrg, entryLabel: "START");
        var byAddress = new LinkOptions(LinkMode.IgnoreAllOrg, entryAddress: new Address(0x1000));

        Assert.Equal("START", byLabel.EntryLabel);
        Assert.Equal(new Address(0x1000), byAddress.EntryAddress);
    }

    [Fact]
    public void LinkOptionsCopiesAndProtectsConcatenationOrderAndComparesByValue()
    {
        var sourceOrder = new List<string> { "main", "library" };
        var options = new LinkOptions(LinkMode.SingleOrgBase, "main", sourceOrder);
        sourceOrder[0] = "changed";

        Assert.Equal(new[] { "main", "library" }, options.ConcatenationOrder);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)options.ConcatenationOrder)[0] = "changed");
        Assert.Equal(options, new LinkOptions(LinkMode.SingleOrgBase, "main", ["main", "library"]));
        Assert.NotEqual(options, new LinkOptions(LinkMode.SingleOrgBase, "main", ["library", "main"]));
        Assert.Equal(options.GetHashCode(), new LinkOptions(LinkMode.SingleOrgBase, "main", ["main", "library"]).GetHashCode());
    }

    [Fact]
    public void SourceNamesInTheOrderCannotBeEmpty()
    {
        Assert.Throws<ArgumentException>(() => new LinkOptions(
            LinkMode.SingleOrgBase,
            firstSourceName: "main",
            concatenationOrder: ["main", " "]));
    }
}
