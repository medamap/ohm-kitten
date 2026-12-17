using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class MacroTableTests
{
    private static readonly SourceLocation Header = new("main", 1, 1);

    [Fact]
    public void LimitValuesAreProvisionalButPinned()
    {
        Assert.Equal(256, MacroLimits.MaxMacroDefinitions);
        Assert.Equal(1024, MacroLimits.MaxMacroBodyLines);
        Assert.Equal(256, MacroLimits.MaxReptIterations);
        Assert.Equal(256, MacroLimits.MaxExpansionNesting);
        Assert.Equal(65536, MacroLimits.MaxExpandedLines);
    }

    [Fact]
    public void DefineAndLookupMatchAsciiCaseInsensitively()
    {
        var table = new MacroTable();
        var body = new[]
        {
            LineNode.FromParts(null, new[] { StatementNode.FromText("RET", 8) }, null, new SourceLocation("main", 2, 1), " RET")
        };

        Assert.Empty(table.Define("Foo", body, Header));
        Assert.Equal(1, table.Count);

        Assert.True(table.TryGet("FOO", out var upper));
        Assert.True(table.TryGet("foo", out var lower));
        Assert.NotNull(upper);
        Assert.NotNull(lower);
        Assert.Equal("Foo", upper!.Name);
        Assert.Equal(upper.Id, lower!.Id);
        Assert.Same(body[0], Assert.Single(upper.BodyLines));
        Assert.Equal(Header, upper.HeaderLocation);
        Assert.False(table.TryGet("BAR", out _));
    }

    [Fact]
    public void RedefinitionReplacesSilentlyWithAFreshIdentifier()
    {
        var table = new MacroTable();
        var first = Array.Empty<LineNode>();
        var second = new[]
        {
            LineNode.FromParts(null, new[] { StatementNode.FromText("NOP", 8) }, null, new SourceLocation("main", 9, 1), " NOP")
        };

        Assert.Empty(table.Define("FOO", first, Header));
        Assert.True(table.TryGet("FOO", out var before));

        Assert.Empty(table.Define("foo", second, new SourceLocation("main", 8, 1)));
        Assert.Equal(1, table.Count);
        Assert.True(table.TryGet("FOO", out var after));

        Assert.NotNull(before);
        Assert.NotNull(after);
        Assert.NotEqual(before!.Id, after!.Id);
        Assert.Equal("foo", after.Name);
        Assert.Same(second[0], Assert.Single(after.BodyLines));
    }

    [Fact]
    public void InvalidNameReportsIllegalSymbolAndKeepsTheTable()
    {
        var table = new MacroTable();

        var diagnostics = table.Define("9FOO", Array.Empty<LineNode>(), Header);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Code.Value);
        Assert.StartsWith("Illegal symbol: ", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(Header, diagnostic.Location);
        Assert.Equal(0, table.Count);
    }

    [Theory]
    [InlineData("MACRO")]
    [InlineData("endm")]
    [InlineData("Rept")]
    [InlineData("EXITM")]
    public void ReservedDirectiveNamesAreRejected(string name)
    {
        var table = new MacroTable();

        var diagnostics = table.Define(name, Array.Empty<LineNode>(), Header);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Code.Value);
        Assert.Contains("reserved directive name", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(0, table.Count);
    }

    [Fact]
    public void DollarLedNamesAreRejected()
    {
        var table = new MacroTable();

        var diagnostics = table.Define("$FOO", Array.Empty<LineNode>(), Header);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Code.Value);
        Assert.Contains("$-command frame", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(0, table.Count);
    }

    [Fact]
    public void OversizedBodyReportsWorkOverflowAndKeepsTheTable()
    {
        var table = new MacroTable();
        var body = new LineNode[MacroLimits.MaxMacroBodyLines + 1];
        for (var index = 0; index < body.Length; index++)
        {
            body[index] = LineNode.FromParts(
                null,
                new[] { StatementNode.FromText("NOP", 8) },
                null,
                new SourceLocation("main", 2 + index, 1),
                " NOP");
        }

        var diagnostics = table.Define("FOO", body, Header);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Code.Value);
        Assert.StartsWith("ﾏｸﾛﾜｰｸ overflow!", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(Header, diagnostic.Location);
        Assert.Equal(0, table.Count);
    }

    [Fact]
    public void TableOverflowReportsAndKeepsTheTable()
    {
        var table = new MacroTable();
        for (var index = 0; index < MacroLimits.MaxMacroDefinitions; index++)
        {
            Assert.Empty(table.Define(string.Concat("M", index.ToString()), Array.Empty<LineNode>(), Header));
        }

        var diagnostics = table.Define("EXTRA", Array.Empty<LineNode>(), Header);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Code.Value);
        Assert.StartsWith("ﾏｸﾛTBL overflow!", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(MacroLimits.MaxMacroDefinitions, table.Count);
        Assert.False(table.TryGet("EXTRA", out _));
    }

    [Fact]
    public void RedefinitionTakesNoNewSlotWhenFull()
    {
        var table = new MacroTable();
        for (var index = 0; index < MacroLimits.MaxMacroDefinitions; index++)
        {
            Assert.Empty(table.Define(string.Concat("M", index.ToString()), Array.Empty<LineNode>(), Header));
        }

        Assert.Empty(table.Define("M0", Array.Empty<LineNode>(), Header));
        Assert.Equal(MacroLimits.MaxMacroDefinitions, table.Count);
    }

    [Fact]
    public void ReservedIdentifiersAreFreshAndOrdered()
    {
        var table = new MacroTable();
        Assert.Empty(table.Define("FOO", Array.Empty<LineNode>(), Header));

        var first = table.ReserveDefinitionId();
        var second = table.ReserveDefinitionId();

        Assert.True(table.TryGet("FOO", out var definition));
        Assert.NotNull(definition);
        Assert.NotEqual(definition!.Id, first);
        Assert.NotEqual(first, second);
        Assert.True(first.Value < second.Value);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var table = new MacroTable();

        Assert.Throws<ArgumentNullException>(() => table.Define(null!, Array.Empty<LineNode>(), Header));
        Assert.Throws<ArgumentException>(() => table.Define(" ", Array.Empty<LineNode>(), Header));
        Assert.Throws<ArgumentNullException>(() => table.Define("FOO", null!, Header));
        Assert.Throws<ArgumentException>(() => table.Define("FOO", Array.Empty<LineNode>(), new SourceLocation()));
        Assert.Throws<ArgumentNullException>(() => table.TryGet(null!, out _));
    }
}
