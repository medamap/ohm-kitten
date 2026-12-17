using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class DollarCommandParserTests
{
    [Fact]
    public void AddSyntaxRegistersOneResolvableDollarCommandParser()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IDollarCommandParser));

        using var provider = services.BuildServiceProvider();
        var parser = provider.GetRequiredService<IDollarCommandParser>();

        Assert.True(parser.TryParse(StatementNode.FromText("$INCLUDE SUB.ASM", 1), "main", 1, out var result));
        Assert.NotNull(result);
        Assert.True(result!.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var parser = CreateParser();
        var statement = StatementNode.FromText("$INCLUDE SUB.ASM", 1);

        Assert.Throws<ArgumentNullException>(() => parser.TryParse(null!, "main", 1, out _));
        Assert.Throws<ArgumentException>(() => parser.TryParse(statement, "  ", 1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => parser.TryParse(statement, "main", 0, out _));
    }

    [Theory]
    [InlineData("$INCLUDE SUB.ASM", DollarCommandKind.Include)]
    [InlineData("$CHAIN NEXT", DollarCommandKind.Chain)]
    [InlineData("$SW C+", DollarCommandKind.Sw)]
    [InlineData("$LIST ON", DollarCommandKind.List)]
    [InlineData("$LIST", DollarCommandKind.List)]
    [InlineData("$LISTOFF", DollarCommandKind.List)]
    public void HandledHeadsMatchTheirKinds(string text, DollarCommandKind expected)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("$JMP")]
    [InlineData("$JR")]
    [InlineData("$JP")]
    [InlineData("$PHASE")]
    [InlineData("$HITKEY")]
    public void DocumentedLaterTicketHeadsStayDeferred(string head)
    {
        Assert.True(TryParse(head + " X", out var result));
        Assert.NotNull(result);
        Assert.Equal(DollarCommandKind.Deferred, result!.Node.Kind);
        Assert.Equal(head, result.Node.HeadSpelling);
        Assert.Equal("X", result.Node.OperandText);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("$BEGIN MOD", DollarCommandKind.Begin, "$BEGIN", "MOD")]
    [InlineData("$BEGIN", DollarCommandKind.Begin, "$BEGIN", "")]
    [InlineData("$END", DollarCommandKind.End, "$END", "")]
    [InlineData("$begin mod", DollarCommandKind.Begin, "$begin", "mod")]
    [InlineData("$End", DollarCommandKind.End, "$End", "")]
    public void ModuleHeadsFrameWithTheirOperandText(string text, DollarCommandKind expected, string head, string operand)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.Equal(head, result.Node.HeadSpelling);
        Assert.Equal(operand, result.Node.OperandText);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("$IF A=1", DollarCommandKind.If, "$IF", "A=1")]
    [InlineData("$IF", DollarCommandKind.If, "$IF", "")]
    [InlineData("$IF1", DollarCommandKind.If1, "$IF1", "")]
    [InlineData("$IF2", DollarCommandKind.If2, "$IF2", "")]
    [InlineData("$ELSE", DollarCommandKind.Else, "$ELSE", "")]
    [InlineData("$ENDIF", DollarCommandKind.Endif, "$ENDIF", "")]
    [InlineData("$if a=1", DollarCommandKind.If, "$if", "a=1")]
    [InlineData("$else", DollarCommandKind.Else, "$else", "")]
    [InlineData("$EndIf", DollarCommandKind.Endif, "$EndIf", "")]
    public void ConditionalHeadsFrameWithTheirOperandText(string text, DollarCommandKind expected, string head, string operand)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.Equal(head, result.Node.HeadSpelling);
        Assert.Equal(operand, result.Node.OperandText);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("$FOO BAR", "$FOO", "BAR")]
    [InlineData("$", "$", "")]
    [InlineData("$00", "$00", "")]
    [InlineData("$NO", "$NO", "")]
    [InlineData("$INCLUDEX A", "$INCLUDEX", "A")]
    public void UnattestedDollarHeadsStayUnknownWithoutDiagnostics(string text, string head, string operand)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(DollarCommandKind.Unknown, result!.Node.Kind);
        Assert.Equal(head, result.Node.HeadSpelling);
        Assert.Equal(operand, result.Node.OperandText);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("LD A,0")]
    [InlineData("RET")]
    [InlineData("DB 1")]
    [InlineData("END")]
    [InlineData("MACRO FOO")]
    [InlineData(":")]
    public void OtherStatementsAreLeftForLaterStages(string text)
    {
        Assert.False(TryParse(text, out var result));
        Assert.Null(result);
    }

    [Theory]
    [InlineData("$include sub.asm", DollarCommandKind.Include, "$include")]
    [InlineData("$Chain Next", DollarCommandKind.Chain, "$Chain")]
    [InlineData("$sw c+", DollarCommandKind.Sw, "$sw")]
    [InlineData("$list on", DollarCommandKind.List, "$list")]
    [InlineData("$if 1", DollarCommandKind.If, "$if")]
    public void MatchingIgnoresAsciiCaseAndKeepsTheSpelling(string text, DollarCommandKind expected, string head)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.Equal(head, result.Node.HeadSpelling);
    }

    [Theory]
    [InlineData("$INCLUDE   SUB.ASM  ", "SUB.ASM")]
    [InlineData("$INCLUDE\tSUB.ASM\t", "SUB.ASM")]
    [InlineData("$SW  C+, M-", "C+, M-")]
    [InlineData("$LIST", "")]
    [InlineData("$INCLUDE   ", "")]
    public void OperandTextIsTrimmedButOtherwiseOpaque(string text, string expected)
    {
        Assert.True(TryParse(text, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.OperandText);
    }

    [Fact]
    public void HeadWithoutSeparatorStaysUnknown()
    {
        Assert.True(TryParse("$INCLUDE\"SUB.ASM\"", out var result));
        Assert.NotNull(result);
        Assert.Equal(DollarCommandKind.Unknown, result!.Node.Kind);
        Assert.Equal("$INCLUDE\"SUB.ASM\"", result.Node.HeadSpelling);
        Assert.Equal(string.Empty, result.Node.OperandText);
    }

    [Fact]
    public void StatementColumnDoesNotAffectFraming()
    {
        var parser = CreateParser();
        var statement = StatementNode.FromText("$SW C+", 9);

        Assert.True(parser.TryParse(statement, "main", 12, out var result));
        Assert.NotNull(result);
        Assert.Equal(DollarCommandKind.Sw, result!.Node.Kind);
        Assert.Equal("C+", result.Node.OperandText);
    }

    private static bool TryParse(string text, out DollarCommandParseResult? result) =>
        CreateParser().TryParse(StatementNode.FromText(text, 1), "main", 1, out result);

    private static IDollarCommandParser CreateParser()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IDollarCommandParser>();
    }
}
