using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ScopeDirectiveParserTests
{
    [Fact]
    public void AddSyntaxRegistersOneResolvableScopeDirectiveParser()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IScopeDirectiveParser));

        using var provider = services.BuildServiceProvider();
        var parser = provider.GetRequiredService<IScopeDirectiveParser>();

        Assert.True(parser.TryParse(StatementNode.FromText("PUBLIC OUT", 1), "main", 1, out var result));
        Assert.NotNull(result);
        Assert.True(result!.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var parser = CreateParser();
        var statement = StatementNode.FromText("PUBLIC OUT", 1);

        Assert.Throws<ArgumentNullException>(() => parser.TryParse(null!, "main", 1, out _));
        Assert.Throws<ArgumentException>(() => parser.TryParse(statement, "  ", 1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => parser.TryParse(statement, "main", 0, out _));
    }

    [Theory]
    [InlineData("PUBLIC OUT", ScopeDirectiveKind.Public, "PUBLIC")]
    [InlineData("EXTRN IN", ScopeDirectiveKind.Extern, "EXTRN")]
    [InlineData("public out", ScopeDirectiveKind.Public, "public")]
    [InlineData("Extrn In", ScopeDirectiveKind.Extern, "Extrn")]
    public void HandledHeadsMatchTheirKindsAndKeepTheSpelling(string text, ScopeDirectiveKind expected, string head)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.Equal(head, result.Node.HeadSpelling);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("PUBLIC OUT1,OUT2", new[] { "OUT1", "OUT2" })]
    [InlineData("PUBLIC  OUT1 ,  OUT2  ", new[] { "OUT1", "OUT2" })]
    [InlineData("EXTRN\tIN1\t,\tIN2", new[] { "IN1", "IN2" })]
    [InlineData("PUBLIC MOD::X, $$G", new[] { "MOD::X", "$$G" })]
    public void NamesAreSplitOnCommasAndTrimmed(string text, string[] expected)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Names);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("PUBLIC")]
    [InlineData("EXTRN   ")]
    public void BareHeadCarriesNoNamesAndNoDiagnostics(string text)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Empty(result!.Node.Names);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void EmptyNameItemReportsSyntaxErrorAndKeepsTheOtherNames()
    {
        Assert.True(TryParse("PUBLIC OUT1,,OUT2", out var result));
        Assert.NotNull(result);

        Assert.Equal(new[] { "OUT1", "OUT2" }, result!.Node.Names);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Equal("Syntax error: an empty name item declares nothing.", diagnostic.Message);
        Assert.Equal(new OhmKitten.Common.Domain.SourceLocation("main", 1, 13), diagnostic.Location);
    }

    [Fact]
    public void LeadingSeparatorReportsSyntaxError()
    {
        Assert.True(TryParse("EXTRN ,IN", out var result));
        Assert.NotNull(result);

        Assert.Equal(new[] { "IN" }, result!.Node.Names);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
    }

    [Theory]
    [InlineData("LD A,0")]
    [InlineData("DB 1")]
    [InlineData("END")]
    [InlineData("PUBLICATION X")]
    [InlineData("EXTRNS X")]
    [InlineData("$BEGIN M")]
    public void OtherStatementsAreLeftForLaterStages(string text)
    {
        Assert.False(TryParse(text, out var result));
        Assert.Null(result);
    }

    [Fact]
    public void StatementColumnShiftsTheDiagnosticPosition()
    {
        var parser = CreateParser();
        var statement = StatementNode.FromText("PUBLIC A,,B", 9);

        Assert.True(parser.TryParse(statement, "main", 12, out var result));
        Assert.NotNull(result);

        var diagnostic = Assert.Single(result!.Diagnostics);
        Assert.Equal(new OhmKitten.Common.Domain.SourceLocation("main", 12, 18), diagnostic.Location);
    }

    private static bool TryParse(string text, out ScopeDirectiveParseResult? result) =>
        CreateParser().TryParse(StatementNode.FromText(text, 1), "main", 1, out result);

    private static IScopeDirectiveParser CreateParser()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IScopeDirectiveParser>();
    }
}
