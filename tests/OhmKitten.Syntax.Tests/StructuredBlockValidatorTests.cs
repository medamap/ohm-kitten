using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class StructuredBlockValidatorTests
{
    [Fact]
    public void AddSyntaxRegistersOneResolvableStructuredBlockValidator()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IStructuredBlockValidator));

        using var provider = services.BuildServiceProvider();
        var validator = provider.GetRequiredService<IStructuredBlockValidator>();
        var parser = provider.GetRequiredService<IStructuredStatementParser>();

        var result = validator.Validate(new[] { TextLine(1, "RET") }, parser);

        Assert.True(result.IsValid);
        Assert.Single(result.Lines);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var validator = CreateValidator();
        var parser = CreateParser();
        var lines = new[] { TextLine(1, "RET") };

        Assert.Throws<ArgumentNullException>(() => validator.Validate(null!, parser));
        Assert.Throws<ArgumentNullException>(() => validator.Validate(lines, null!));
        Assert.Throws<ArgumentException>(() =>
            validator.Validate(new ExpandedLineNode[] { TextLine(1, "RET"), null! }, parser));
    }

    [Fact]
    public void LimitsMatchTheRaisedAndOriginalValues()
    {
        Assert.Equal(256, StructuredLimits.MaxStructureNesting);
        Assert.Equal(16, StructuredLimits.OriginalMaxStructureNesting);
    }

    [Fact]
    public void EmptyInputYieldsAnEmptyResult()
    {
        var result = Run(Array.Empty<ExpandedLineNode>());

        Assert.Empty(result.Lines);
        Assert.Empty(result.Occurrences);
        Assert.Empty(result.Diagnostics);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void LinesWithoutStructuredStatementsPassThroughUntouched()
    {
        var plain = TextLine(1, "RET");
        var labeled = TextLine(2, "LD A,0", symbol: "LOOP");
        var shared = SharedLine(3, "LD A,0", 9, "LD B,0", 17);
        var comment = TextLine(4, "NOP", comment: "done");
        var input = new[] { plain, labeled, shared, comment };

        var result = Run(input);

        Assert.Equal(input.Length, result.Lines.Count);
        for (var index = 0; index < input.Length; index++)
        {
            Assert.Same(input[index], result.Lines[index]);
        }

        Assert.Empty(result.Occurrences);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void BlockIfWithElseChainValidates()
    {
        var input = new[]
        {
            TextLine(1, "IF A>=8 THEN"),
            TextLine(2, "LD B,1"),
            TextLine(3, "EF A=9 THEN"),
            TextLine(4, "LD B,2"),
            TextLine(5, "EF"),
            TextLine(6, "LD B,3"),
            TextLine(7, "FI")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            new[]
            {
                StructuredStatementKind.IfBlock,
                StructuredStatementKind.ElseIfBlock,
                StructuredStatementKind.Else,
                StructuredStatementKind.EndIf
            },
            OccurrenceKinds(result));
    }

    [Fact]
    public void NestedLoopsAndAnonymousBlocksValidate()
    {
        var input = new[]
        {
            TextLine(1, "WHILE C<>0 {"),
            TextLine(2, "UNTIL D=0 {"),
            TextLine(3, "DO B {"),
            TextLine(4, "{"),
            TextLine(5, "LD A,0"),
            TextLine(6, "}"),
            TextLine(7, "}"),
            TextLine(8, "}"),
            TextLine(9, "}")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(8, result.Occurrences.Count);
    }

    [Fact]
    public void LineIfSkipsItsBody()
    {
        var input = new[] { SharedLine(1, "IF A=8", 1, "LD B,0", 9) };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        var occurrence = Assert.Single(result.Occurrences);
        Assert.Equal(StructuredStatementKind.IfLine, occurrence.Node.Kind);
        Assert.Equal(0, occurrence.LineIndex);
        Assert.Equal(0, occurrence.StatementIndex);
    }

    [Fact]
    public void ExitInLineBodyIsKeptWithoutDiagnostics()
    {
        var input = new[] { SharedLine(2, "IF A=1", 1, "EXIT", 9) };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            new[] { StructuredStatementKind.IfLine, StructuredStatementKind.Exit },
            OccurrenceKinds(result));
    }

    [Fact]
    public void StructuredHeadInLineBodyReportsLineNestingOnce()
    {
        var input = new[] { SharedLine(4, "IF A=8", 1, "WHILE B {", 9) };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Line IF nesting: 'WHILE' must not appear in a line IF body.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 4, 9), diagnostic.Diagnostic.Location);

        var occurrence = Assert.Single(result.Occurrences);
        Assert.Equal(StructuredStatementKind.IfLine, occurrence.Node.Kind);
    }

    [Fact]
    public void CloserInLineBodyIsNotProcessedAsStructure()
    {
        var input = new[] { SharedLine(1, "IF A=1", 1, "FI", 8) };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(new SourceLocation("main", 1, 8), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void ElseOutsideIfReportsStructError()
    {
        var input = new[] { TextLine(1, "EF B=2 THEN") };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Struct error: EF has no open IF.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void ElseInsideLoopReportsStructError()
    {
        var input = new[]
        {
            TextLine(1, "WHILE A {"),
            TextLine(2, "EF B=2 THEN"),
            TextLine(3, "}")
        };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Struct error: EF has no open IF.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 2, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void ElseAfterBareElseReportsStructError()
    {
        var input = new[]
        {
            TextLine(1, "IF A=1 THEN"),
            TextLine(2, "EF"),
            TextLine(3, "EF B=2 THEN"),
            TextLine(4, "FI")
        };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Struct error: EF appears after a bare EF in one IF block.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 3, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void StrayFiReportsStructError()
    {
        var input = new[] { TextLine(1, "FI") };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Struct error: FI has no open IF.", diagnostic.Diagnostic.Message);
    }

    [Fact]
    public void MismatchedFiKeepsTheOpenBlock()
    {
        var input = new[]
        {
            TextLine(1, "WHILE A {"),
            TextLine(2, "FI"),
            TextLine(3, "}")
        };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Struct error: FI does not close the open WHILE block.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 2, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void StrayBraceReportsStructError()
    {
        var input = new[] { TextLine(1, "}") };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Struct error: '}' has no open block.", diagnostic.Diagnostic.Message);
    }

    [Fact]
    public void MismatchedBraceKeepsTheOpenBlock()
    {
        var input = new[]
        {
            TextLine(1, "IF A=1 THEN"),
            TextLine(2, "}"),
            TextLine(3, "FI")
        };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Struct error: '}' does not close the open IF block.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 2, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void MismatchedCloserCascadesIntoUnclosed()
    {
        var input = new[]
        {
            TextLine(1, "IF A=1 THEN"),
            TextLine(2, "}")
        };

        var result = Run(input);

        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Equal("Struct error: '}' does not close the open IF block.", result.Diagnostics[0].Diagnostic.Message);
        Assert.Equal("Struct error: the IF block has no FI.", result.Diagnostics[1].Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 1, 1), result.Diagnostics[1].Diagnostic.Location);
    }

    [Fact]
    public void UnclosedBlocksDrainInsideOutAtOpenPositions()
    {
        var input = new[]
        {
            TextLine(1, "IF A=1 THEN"),
            TextLine(2, "WHILE B {")
        };

        var result = Run(input);

        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Equal("OHM-STR-001", result.Diagnostics[0].Diagnostic.Code.Value);
        Assert.Equal("Struct error: the WHILE block has no '}'.", result.Diagnostics[0].Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 2, 1), result.Diagnostics[0].Diagnostic.Location);
        Assert.Equal("Struct error: the IF block has no FI.", result.Diagnostics[1].Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 1, 1), result.Diagnostics[1].Diagnostic.Location);
    }

    [Fact]
    public void AnonymousBlockReportsItsOwnUnclosedShape()
    {
        var input = new[] { TextLine(5, "{") };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("Struct error: the '{' block has no '}'.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 5, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void NestingAtTheLimitValidates()
    {
        var lines = new ExpandedLineNode[512];
        for (var index = 0; index < 256; index++)
        {
            lines[index] = TextLine(index + 1, "IF A=1 THEN");
        }

        for (var index = 0; index < 256; index++)
        {
            lines[256 + index] = TextLine(257 + index, "FI");
        }

        var result = Run(lines);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(512, result.Occurrences.Count);
    }

    [Fact]
    public void NestingPastTheLimitReportsOverflowAndStillPairs()
    {
        var lines = new ExpandedLineNode[257];
        for (var index = 0; index < 257; index++)
        {
            lines[index] = TextLine(index + 1, "IF A=1 THEN");
        }

        var result = Run(lines);

        Assert.Equal(257, result.Occurrences.Count);
        Assert.Equal(258, result.Diagnostics.Count);

        var overflow = result.Diagnostics[0];
        Assert.Equal("OHM-STR-003", overflow.Diagnostic.Code.Value);
        Assert.Equal("Struct stack overflow!: structured nesting exceeds 256 levels.", overflow.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 257, 1), overflow.Diagnostic.Location);

        for (var index = 1; index < result.Diagnostics.Count; index++)
        {
            Assert.Equal("OHM-STR-001", result.Diagnostics[index].Diagnostic.Code.Value);
        }
    }

    [Fact]
    public void MissingThenRecoveryStillPairsWithFi()
    {
        var input = new[]
        {
            TextLine(1, "IF A=8"),
            TextLine(2, "FI")
        };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(2, result.Occurrences.Count);
    }

    [Fact]
    public void MissingBraceRecoveryStillPairsWithCloseBrace()
    {
        var input = new[]
        {
            TextLine(1, "WHILE A"),
            TextLine(2, "}")
        };

        var result = Run(input);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-STR-002", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(2, result.Occurrences.Count);
    }

    [Fact]
    public void ElseLineConsumesItsBody()
    {
        var input = new[]
        {
            TextLine(1, "IF A=1 THEN"),
            SharedLine(2, "EF", 1, "LD B,0", 5),
            TextLine(3, "FI")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            new[]
            {
                StructuredStatementKind.IfBlock,
                StructuredStatementKind.ElseLine,
                StructuredStatementKind.EndIf
            },
            OccurrenceKinds(result));
    }

    [Fact]
    public void BlockElseWithContinuationKeepsTheTrailingStatement()
    {
        var input = new[]
        {
            TextLine(1, "IF A=1 THEN"),
            SharedLine(2, "EF THEN", 1, "LD B,0", 9),
            TextLine(3, "FI")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            new[]
            {
                StructuredStatementKind.IfBlock,
                StructuredStatementKind.Else,
                StructuredStatementKind.EndIf
            },
            OccurrenceKinds(result));
    }

    [Fact]
    public void StructuredOpenerAfterOrdinaryStatementOnOneLineOpens()
    {
        var input = new[]
        {
            SharedLine(1, "LD A,0", 1, "WHILE B {", 9),
            TextLine(2, "}")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        var occurrence = Assert.Single(result.Occurrences, item => item.Node.Kind == StructuredStatementKind.WhileLoop);
        Assert.Equal(0, occurrence.LineIndex);
        Assert.Equal(1, occurrence.StatementIndex);
    }

    [Fact]
    public void ExitAnywhereStaysSilentForTheLowering()
    {
        var input = new[]
        {
            TextLine(1, "EXIT"),
            TextLine(2, "WHILE A {"),
            TextLine(3, "EXIT 2"),
            TextLine(4, "}")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(4, result.Occurrences.Count);
    }

    [Fact]
    public void MatchingIgnoresAsciiCase()
    {
        var input = new[]
        {
            TextLine(1, "if a=1 then"),
            TextLine(2, "ef b=2 then"),
            TextLine(3, "fi")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, result.Occurrences.Count);
    }

    [Fact]
    public void ParserDiagnosticsCarryTheIncomingProvenanceChain()
    {
        var line = LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("WHILE C", 1) },
            null,
            new SourceLocation("inc", 7, 1),
            "WHILE C");
        var chained = ExpandedLineNode.FromParts(
            line,
            LineProvenance.FromOrigin(new SourceLocation("inc", 7, 1)).WithInclude(
                IncludeFrame.FromParts(new SourceLocation("main", 2, 1), "inc")));

        var result = Run(new[] { chained });

        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Equal("OHM-STR-002", result.Diagnostics[0].Diagnostic.Code.Value);
        Assert.Equal(new SourceLocation("inc", 7, 1), result.Diagnostics[0].Diagnostic.Location);
        Assert.Equal(chained.Provenance, result.Diagnostics[0].Provenance);
        Assert.True(result.Diagnostics[0].Provenance.HasIncludes);
        Assert.Equal("OHM-STR-001", result.Diagnostics[1].Diagnostic.Code.Value);
    }

    [Fact]
    public void BracketDelimitedLoopsAndAnonymousBlocksValidate()
    {
        var input = new[]
        {
            TextLine(1, "WHILE C<>0 ["),
            TextLine(2, "UNTIL D=0 ["),
            TextLine(3, "DO B,8 ["),
            TextLine(4, "["),
            TextLine(5, "LD A,0"),
            TextLine(6, "]"),
            TextLine(7, "]"),
            TextLine(8, "]"),
            TextLine(9, "]")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(8, result.Occurrences.Count);
    }

    [Fact]
    public void MixedBraceAndBracketBlocksValidate()
    {
        var input = new[]
        {
            TextLine(1, "WHILE C<>0 {"),
            TextLine(2, "DO B,4 ["),
            TextLine(3, "{"),
            TextLine(4, "NOP"),
            TextLine(5, "}"),
            TextLine(6, "]"),
            TextLine(7, "}")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(6, result.Occurrences.Count);
    }

    [Fact]
    public void PostTestLoopsWithInlineAndMultiLineBracketsValidate()
    {
        var input = new[]
        {
            TextLine(1, "["),
            TextLine(2, "INC A"),
            TextLine(3, "] UNTIL C"),
            SharedLine(4, "[ INC A", 3, "SBC HL,DE ] UNTIL C", 11),
            TextLine(5, "[ INC A ] WHILE NZ")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            new[]
            {
                StructuredStatementKind.OpenBrace,
                StructuredStatementKind.CloseBrace,
                StructuredStatementKind.OpenBrace,
                StructuredStatementKind.CloseBrace,
                StructuredStatementKind.OpenBrace,
                StructuredStatementKind.CloseBrace
            },
            OccurrenceKinds(result));
    }

    [Fact]
    public void BlockIfFullFormsWithElseIfElseEndIfAndColonThenValidate()
    {
        var colonIf = ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("IF A=1", 1) },
            null,
            new SourceLocation("main", 1, 1),
            "IF A=1 :"));
        var colonElseIf = ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("ELSEIF A=2", 1) },
            null,
            new SourceLocation("main", 3, 1),
            "ELSEIF A=2 :"));

        var input = new[]
        {
            colonIf,
            TextLine(2, "IF C THEN INC A"),
            colonElseIf,
            TextLine(4, "DO B,0 ["),
            TextLine(5, "]"),
            TextLine(6, "ELSE"),
            TextLine(7, "NOP"),
            TextLine(8, "ENDIF")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            new[]
            {
                StructuredStatementKind.IfBlock,
                StructuredStatementKind.IfLine,
                StructuredStatementKind.ElseIfBlock,
                StructuredStatementKind.DoLoop,
                StructuredStatementKind.CloseBrace,
                StructuredStatementKind.Else,
                StructuredStatementKind.EndIf
            },
            OccurrenceKinds(result));
    }

    [Fact]
    public void BracketedSymbolInsideBlockIsNotConfusedWithDelimiter()
    {
        var input = new[]
        {
            TextLine(1, "["),
            TextLine(2, "[TLS_ROT]"),
            TextLine(3, "LD A,[HL]"),
            TextLine(4, "]")
        };

        var result = Run(input);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            new[] { StructuredStatementKind.OpenBrace, StructuredStatementKind.CloseBrace },
            OccurrenceKinds(result));
    }

    private static StructuredValidationResult Run(IReadOnlyList<ExpandedLineNode> lines) =>
        CreateValidator().Validate(lines, CreateParser());

    private static StructuredStatementKind[] OccurrenceKinds(StructuredValidationResult result)
    {
        var kinds = new StructuredStatementKind[result.Occurrences.Count];
        for (var index = 0; index < result.Occurrences.Count; index++)
        {
            kinds[index] = result.Occurrences[index].Node.Kind;
        }

        return kinds;
    }

    private static ExpandedLineNode TextLine(
        int number,
        string statement,
        string? symbol = null,
        string? comment = null,
        int column = 1) =>
        ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            symbol,
            new[] { StatementNode.FromText(statement, column) },
            comment,
            new SourceLocation("main", number, 1),
            statement));

    private static ExpandedLineNode SharedLine(
        int number,
        string first,
        int firstColumn,
        string second,
        int secondColumn) =>
        ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            null,
            new[] { StatementNode.FromText(first, firstColumn), StatementNode.FromText(second, secondColumn) },
            null,
            new SourceLocation("main", number, 1),
            string.Concat(first, " : ", second)));

    private static IStructuredBlockValidator CreateValidator()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IStructuredBlockValidator>();
    }

    private static IStructuredStatementParser CreateParser()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IStructuredStatementParser>();
    }
}
