using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class StructuredStatementParserTests
{
    [Fact]
    public void AddSyntaxRegistersOneResolvableStructuredStatementParser()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IStructuredStatementParser));

        using var provider = services.BuildServiceProvider();
        var parser = provider.GetRequiredService<IStructuredStatementParser>();

        Assert.True(parser.TryParse(SingleLine("IF A=8 THEN"), 0, out var result));
        Assert.NotNull(result);
        Assert.True(result!.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var parser = CreateParser();
        var line = SingleLine("IF A=8 THEN");

        Assert.Throws<ArgumentNullException>(() => parser.TryParse(null!, 0, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => parser.TryParse(line, -1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => parser.TryParse(line, 1, out _));
    }

    [Theory]
    [InlineData("LD A,0")]
    [InlineData("DB 1")]
    [InlineData("IFX A=1")]
    [InlineData("XIF A=1")]
    [InlineData("$IF 1")]
    [InlineData("EXITM")]
    [InlineData("THEN")]
    [InlineData("AND A,B")]
    [InlineData("{{")]
    public void OtherStatementsAreLeftForLaterStages(string text)
    {
        Assert.False(TryParse(SingleLine(text), 0, out var result));
        Assert.Null(result);
    }

    [Fact]
    public void BlockIfKeepsTheConditionAndSpelling()
    {
        Assert.True(TryParse(SingleLine("if C<>7 then"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfBlock, result!.Node.Kind);
        Assert.Equal("if", result.Node.HeadSpelling);
        Assert.Equal("C<>7 then", result.Node.OperandText);
        Assert.False(result.HasDiagnostics);

        var condition = result.Node.Condition;
        Assert.NotNull(condition);
        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal("<>", condition.OperatorToken);
    }

    [Fact]
    public void InlineBodyAfterThenIsAllowed()
    {
        Assert.True(TryParse(SingleLine("IF C THEN LD A,0"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfLine, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void LineIfNeedsFollowingStatements()
    {
        var line = SharedLine("IF A=8", 1, "LD B,0", 9);

        Assert.True(TryParse(line, 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfLine, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.False(result.HasDiagnostics);

        Assert.False(TryParse(line, 1, out var trailing));
        Assert.Null(trailing);
    }

    [Fact]
    public void BareIfReportsMissingThenWithBlockRecovery()
    {
        Assert.True(TryParse(SingleLine("IF A=8"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfBlock, result!.Node.Kind);
        Assert.Null(result.Node.Condition);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Code.Value);
        Assert.Equal("Missing THEN: the IF statement has neither THEN nor a same-line body.", diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 3, 1), diagnostic.Location);
    }

    [Fact]
    public void BrokenBlockConditionReportsIllegalExpression()
    {
        Assert.True(TryParse(SingleLine("IF A= THEN"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfBlock, result!.Node.Kind);
        Assert.Null(result.Node.Condition);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Code.Value);
        Assert.Equal("Illegal expression: a comparison needs two terms.", diagnostic.Message);
    }

    [Fact]
    public void LineIfConditionRejectsLogicalOperators()
    {
        var line = SharedLine("IF A=1 AND B=2", 1, "NOP", 17);

        Assert.True(TryParse(line, 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfLine, result!.Node.Kind);
        Assert.Null(result.Node.Condition);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-008", diagnostic.Code.Value);
        Assert.Equal("Illegal OR/AND: 'AND' is not allowed in this condition.", diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 3, 1), diagnostic.Location);
    }

    [Fact]
    public void BlockIfConditionAcceptsLogicalOperators()
    {
        Assert.True(TryParse(SingleLine("IF A=1 AND B=2 THEN"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfBlock, result!.Node.Kind);
        Assert.Equal("AND", result.Node.Condition!.OperatorToken);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void ThenNeedsWordBoundaries()
    {
        Assert.True(TryParse(SingleLine("IF ATHEN=1 THEN"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfBlock, result!.Node.Kind);
        Assert.Equal("ATHEN", result.Node.Condition!.Left!.Name);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void GluedThenIsNotAThen()
    {
        Assert.True(TryParse(SingleLine("IF A=8THEN"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfBlock, result!.Node.Kind);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Code.Value);
    }

    [Theory]
    [InlineData("EF B=2 THEN", StructuredStatementKind.ElseIfBlock)]
    [InlineData("EF THEN", StructuredStatementKind.Else)]
    [InlineData("EF", StructuredStatementKind.Else)]
    public void ElseIfBlockFormsAreClassified(string text, StructuredStatementKind expected)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(expected, result!.Node.Kind);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void ElseIfLineNeedsFollowingStatements()
    {
        var line = SharedLine("EF B=2", 1, "LD B,0", 8);

        Assert.True(TryParse(line, 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.ElseIfLine, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void BareElseLineIsClassified()
    {
        var line = SharedLine("EF", 1, "LD B,0", 5);

        Assert.True(TryParse(line, 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.ElseLine, result!.Node.Kind);
        Assert.Null(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void ElseIfConditionReportsMissingThenWithBlockRecovery()
    {
        Assert.True(TryParse(SingleLine("EF B=2"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.ElseIfBlock, result!.Node.Kind);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Code.Value);
        Assert.Equal("Missing THEN: the EF statement has neither THEN nor a same-line body.", diagnostic.Message);
    }

    [Theory]
    [InlineData("WHILE", StructuredStatementKind.WhileLoop)]
    [InlineData("UNTIL", StructuredStatementKind.UntilLoop)]
    public void LoopsNeedABraceAndACondition(string head, StructuredStatementKind expected)
    {
        Assert.True(TryParse(SingleLine(string.Concat(head, " C<>0 {")), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(expected, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("WHILE C<>0", StructuredStatementKind.WhileLoop, "WHILE")]
    [InlineData("UNTIL C<>0", StructuredStatementKind.UntilLoop, "UNTIL")]
    public void LoopsWithoutBraceReportMissingBraceWithRecovery(string text, StructuredStatementKind expected, string name)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(expected, result!.Node.Kind);
        Assert.Null(result.Node.Condition);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Code.Value);
        Assert.Equal(string.Concat("Missing left brace: the ", name, " statement needs '{'."), diagnostic.Message);
    }

    [Fact]
    public void EmptyLoopConditionReportsIllegalExpression()
    {
        Assert.True(TryParse(SingleLine("WHILE {"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.WhileLoop, result!.Node.Kind);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Code.Value);
        Assert.Equal("Illegal expression: a condition is required.", diagnostic.Message);
    }

    [Fact]
    public void DoAcceptsAnOptionalCount()
    {
        Assert.True(TryParse(SingleLine("DO B {"), 0, out var counted));
        Assert.NotNull(counted);
        Assert.Equal(StructuredStatementKind.DoLoop, counted!.Node.Kind);
        Assert.Equal(ExpressionNodeKind.SymbolReference, counted.Node.Condition!.Kind);
        Assert.False(counted.HasDiagnostics);

        Assert.True(TryParse(SingleLine("DO {"), 0, out var bare));
        Assert.NotNull(bare);
        Assert.Equal(StructuredStatementKind.DoLoop, bare!.Node.Kind);
        Assert.Null(bare.Node.Condition);
        Assert.False(bare.HasDiagnostics);
    }

    [Fact]
    public void DoWithoutBraceReportsMissingBrace()
    {
        Assert.True(TryParse(SingleLine("DO B"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.DoLoop, result!.Node.Kind);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Code.Value);
        Assert.Equal("Missing left brace: the DO statement needs '{'.", diagnostic.Message);
    }

    [Fact]
    public void DoCountRejectsLogicalOperatorsAsIllegalExpression()
    {
        Assert.True(TryParse(SingleLine("DO A AND B {"), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.DoLoop, result!.Node.Kind);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Code.Value);
        Assert.Equal("Illegal expression: 'AND' is not allowed in this condition.", diagnostic.Message);
    }

    [Theory]
    [InlineData("EXIT", "")]
    [InlineData("EXIT 2", "2")]
    [InlineData("FI", "")]
    [InlineData("FI extra", "extra")]
    [InlineData("{", "")]
    [InlineData("{ LD A,1", "LD A,1")]
    [InlineData("}", "")]
    public void OperandFreeShapesKeepTheirOperandText(string text, string operand)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(operand, result!.Node.OperandText);
        Assert.Null(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("EXIT", StructuredStatementKind.Exit)]
    [InlineData("FI", StructuredStatementKind.EndIf)]
    [InlineData("{", StructuredStatementKind.OpenBrace)]
    [InlineData("}", StructuredStatementKind.CloseBrace)]
    public void OperandFreeShapesMatchTheirKinds(string text, StructuredStatementKind expected)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(expected, result!.Node.Kind);
    }

    [Fact]
    public void StatementColumnShiftsTheDiagnosticPosition()
    {
        var line = LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("WHILE C", 9) },
            null,
            new SourceLocation("main", 12, 1),
            "        WHILE C");

        Assert.True(TryParse(line, 0, out var result));
        Assert.NotNull(result);

        var diagnostic = Assert.Single(result!.Diagnostics);
        Assert.Equal(new SourceLocation("main", 12, 9), diagnostic.Location);
    }

    [Fact]
    public void StructuredHeadAfterIfIsALineIfForTheValidator()
    {
        var line = SharedLine("IF A=1", 1, "FI", 8);

        Assert.True(TryParse(line, 0, out var result));
        Assert.NotNull(result);

        Assert.Equal(StructuredStatementKind.IfLine, result!.Node.Kind);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("IF Z LABEL RET")]
    [InlineData("IF Z CALL LABEL RET")]
    [InlineData("IF Z JP LABEL")]
    public void SingleLineIfWithConditionAndInlineBodyParsesAsIfLine(string text)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);
        Assert.Equal(StructuredStatementKind.IfLine, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.Equal(ExpressionNodeKind.SymbolReference, result.Node.Condition!.Kind);
        Assert.Equal("Z", result.Node.Condition.Name);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("WHILE C<>0 [", StructuredStatementKind.WhileLoop)]
    [InlineData("UNTIL C<>0 [", StructuredStatementKind.UntilLoop)]
    [InlineData("DO B [", StructuredStatementKind.DoLoop)]
    [InlineData("DO [", StructuredStatementKind.DoLoop)]
    [InlineData("[", StructuredStatementKind.OpenBrace)]
    [InlineData("[ INC A", StructuredStatementKind.OpenBrace)]
    [InlineData("]", StructuredStatementKind.CloseBrace)]
    public void BracketDelimitersAreAcceptedForLoopsAndAnonymousBlocks(string text, StructuredStatementKind expected)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("DO B,0 [")]
    [InlineData("DO DE,80*25 [")]
    [InlineData("DO (!YLP),25 [")]
    [InlineData("DO B,8 {")]
    public void DoCountedFormWithCommaAndExpressionIsAccepted(string text)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);
        Assert.Equal(StructuredStatementKind.DoLoop, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("} WHILE C<>0")]
    [InlineData("] UNTIL C")]
    [InlineData("] WHILE A=0 OR B=1")]
    public void PostTestLoopCloserParsesTrailingWhileAndUntilConditions(string text)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);
        Assert.Equal(StructuredStatementKind.CloseBrace, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("ELSEIF B=2 THEN", StructuredStatementKind.ElseIfBlock)]
    [InlineData("ELSE", StructuredStatementKind.Else)]
    [InlineData("ENDIF", StructuredStatementKind.EndIf)]
    public void BlockIfAlternateSpellingsAreAccepted(string text, StructuredStatementKind expected)
    {
        Assert.True(TryParse(SingleLine(text), 0, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("IF A=1 :", "IF A=1", StructuredStatementKind.IfBlock)]
    [InlineData("IF A=1 AND B=2 : ; comment", "IF A=1 AND B=2", StructuredStatementKind.IfBlock)]
    [InlineData("EF A=2 :", "EF A=2", StructuredStatementKind.ElseIfBlock)]
    [InlineData("ELSEIF A=2 :", "ELSEIF A=2", StructuredStatementKind.ElseIfBlock)]
    public void TrailingColonSubstitutesThenForBlockIf(string originalText, string statementText, StructuredStatementKind expected)
    {
        var line = LineNode.FromParts(
            null,
            new[] { StatementNode.FromText(statementText, 1) },
            null,
            new SourceLocation("main", 3, 1),
            originalText);

        Assert.True(TryParse(line, 0, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.NotNull(result.Node.Condition);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("[HL]")]
    [InlineData("[TLS_ROT]")]
    public void BracketedSymbolHeadIsNotParsedAsOpenBrace(string text)
    {
        Assert.False(TryParse(SingleLine(text), 0, out var result));
        Assert.Null(result);
    }

    private static bool TryParse(LineNode line, int index, out StructuredStatementParseResult? result) =>
        CreateParser().TryParse(line, index, out result);

    private static LineNode SingleLine(string text) =>
        LineNode.FromParts(
            null,
            new[] { StatementNode.FromText(text, 1) },
            null,
            new SourceLocation("main", 3, 1),
            text);

    private static LineNode SharedLine(string first, int firstColumn, string second, int secondColumn) =>
        LineNode.FromParts(
            null,
            new[] { StatementNode.FromText(first, firstColumn), StatementNode.FromText(second, secondColumn) },
            null,
            new SourceLocation("main", 3, 1),
            string.Concat(first, " : ", second));

    private static IStructuredStatementParser CreateParser()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IStructuredStatementParser>();
    }
}
