using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ConditionalFilterTests
{
    [Fact]
    public void AddSyntaxRegistersOneResolvableConditionalFilter()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IConditionalFilter));

        using var provider = services.BuildServiceProvider();
        var filter = provider.GetRequiredService<IConditionalFilter>();
        var evaluator = provider.GetRequiredService<IExpressionEvaluator>();

        var result = filter.Filter(
            new[] { TextLine(1, "RET") },
            evaluator,
            new ConditionalFilterContext(1, 0, new StubResolver()));

        Assert.True(result.IsValid);
        Assert.Single(result.Lines);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var filter = CreateFilter();
        var evaluator = CreateEvaluator();
        var context = new ConditionalFilterContext(1, 0, new StubResolver());
        var lines = new[] { TextLine(1, "RET") };

        Assert.Throws<ArgumentNullException>(() => filter.Filter(null!, evaluator, context));
        Assert.Throws<ArgumentNullException>(() => filter.Filter(lines, null!, context));
        Assert.Throws<ArgumentException>(() => filter.Filter(lines, evaluator, default));
        Assert.Throws<ArgumentException>(() =>
            filter.Filter(new ExpandedLineNode[] { TextLine(1, "RET"), null! }, evaluator, context));
    }

    [Fact]
    public void LimitsMatchTheRaisedAndOriginalValues()
    {
        Assert.Equal(128, ConditionalLimits.MaxIfNesting);
        Assert.Equal(8, ConditionalLimits.OriginalMaxIfNesting);
    }

    [Fact]
    public void EmptyInputYieldsAnEmptyResult()
    {
        var result = Run(Array.Empty<ExpandedLineNode>(), 1, new StubResolver());

        Assert.Empty(result.Lines);
        Assert.Empty(result.Diagnostics);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void LinesWithoutDirectivesPassThroughUntouched()
    {
        var plain = TextLine(1, "RET");
        var labeled = TextLine(2, "LD A,0", symbol: "LOOP");
        var include = TextLine(3, "$INCLUDE SUB.ASM");
        var sw = TextLine(4, "$SW C+");
        var deferred = TextLine(5, "$JMP FAR");
        var shared = SharedLine(6, "LD A,0", 9, "LD B,0", 17);
        var sharedDollar = SharedLine(7, "NOP", 9, "$INCLUDE X", 14);
        var labelOnly = ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            "HERE",
            Array.Empty<StatementNode>(),
            null,
            new SourceLocation("main", 8, 1),
            "HERE:"));
        var input = new[] { plain, labeled, include, sw, deferred, shared, sharedDollar, labelOnly };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(input.Length, result.Lines.Count);
        for (var index = 0; index < input.Length; index++)
        {
            Assert.Same(input[index], result.Lines[index]);
        }

        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void TakenBranchEmitsAndSkipsTheElseRegion()
    {
        var input = new[]
        {
            TextLine(1, "$IF 1"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF"),
            TextLine(6, "RET")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD A,0", "RET" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void SkippedBranchFallsIntoTheElseRegion()
    {
        var input = new[]
        {
            TextLine(1, "$IF 0"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void MissingElseSkipsToEndif()
    {
        var input = new[]
        {
            TextLine(1, "$IF 0"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ENDIF"),
            TextLine(4, "RET")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "RET" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void SymbolConditionsResolveThroughTheContextResolver()
    {
        var resolver = new StubResolver();
        resolver.Define("DEBUG", 1);
        resolver.Define("ZERO", 0);
        var input = new[]
        {
            TextLine(1, "$IF DEBUG"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ENDIF"),
            TextLine(4, "$IF ZERO"),
            TextLine(5, "LD B,0"),
            TextLine(6, "$ELSE"),
            TextLine(7, "LD C,0"),
            TextLine(8, "$ENDIF")
        };

        var result = Run(input, 1, resolver);

        Assert.Equal(new[] { "LD A,0", "LD C,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData("1 = 1", true)]
    [InlineData("1 = 2", false)]
    [InlineData("1 <> 2", true)]
    [InlineData("1 <> 1", false)]
    [InlineData("1 < 2", true)]
    [InlineData("2 < 1", false)]
    [InlineData("2 > 1", true)]
    [InlineData("1 > 2", false)]
    [InlineData("2 <= 2", true)]
    [InlineData("3 <= 2", false)]
    [InlineData("2 >= 2", true)]
    [InlineData("1 >= 2", false)]
    [InlineData("LIMIT = 4", true)]
    [InlineData("LIMIT <> 4", false)]
    public void ComparisonConditionsDecideOnTheComparedValues(string condition, bool expected)
    {
        var resolver = new StubResolver();
        resolver.Define("LIMIT", 4);
        var input = new[]
        {
            TextLine(1, string.Concat("$IF ", condition)),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, 1, resolver);

        Assert.Equal(new[] { expected ? "LD A,0" : "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData(0x3000u, true)]
    [InlineData(0u, false)]
    public void CurrentLocationTermReadsTheContextCounter(uint counter, bool expected)
    {
        var input = new[]
        {
            TextLine(1, "$IF $"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = CreateFilter().Filter(
            input,
            CreateEvaluator(),
            new ConditionalFilterContext(1, counter, new StubResolver()));

        Assert.Equal(new[] { expected ? "LD A,0" : "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData("'A' = 'A'", true)]
    [InlineData("'A' = 'B'", false)]
    [InlineData("'A' = 'a'", false)]
    [InlineData("'A' <> 'B'", true)]
    [InlineData("'A' <> 'A'", false)]
    [InlineData("\"X\" = \"X\"", true)]
    [InlineData("'IT''S' = 'IT''S'", true)]
    public void StringComparisonsUseOrdinalEquality(string condition, bool expected)
    {
        var input = new[]
        {
            TextLine(1, string.Concat("$IF ", condition)),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { expected ? "LD A,0" : "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void UnresolvedSymbolsSkipWithoutDiagnostics()
    {
        var input = new[]
        {
            TextLine(1, "$IF FWD"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ResolverErrorsSurfaceAsDiagnostics()
    {
        var resolver = new StubResolver();
        resolver.Fail("BAD", new Error("OHM-SYN-004", "Illegal expression: the resolver refused 'BAD'."));
        var input = new[]
        {
            TextLine(1, "$IF BAD"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, 1, resolver);

        Assert.Equal(new[] { "LD B,0" }, OutputTexts(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Illegal expression: the resolver refused 'BAD'.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void MalformedResolverErrorCodesFallBackToIllegalExpression()
    {
        var resolver = new StubResolver();
        resolver.Fail("BAD", new Error("NOPE", "boom."));
        var input = new[]
        {
            TextLine(1, "$IF BAD"),
            TextLine(2, "$ENDIF")
        };

        var result = Run(input, 1, resolver);

        Assert.Empty(result.Lines);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("boom.", diagnostic.Diagnostic.Message);
    }

    [Fact]
    public void MalformedConditionsSkipWithIllegalExpression()
    {
        var input = new[]
        {
            TextLine(1, "$IF A ="),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD B,0" }, OutputTexts(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Illegal expression: a comparison needs two terms.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void EmptyConditionsSkipWithIllegalExpression()
    {
        var input = new[]
        {
            TextLine(1, "$IF"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Empty(result.Lines);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Illegal expression: a condition is required.", diagnostic.Diagnostic.Message);
    }

    [Fact]
    public void UnterminatedStringConditionsReportIllegalString()
    {
        var input = new[]
        {
            TextLine(1, "$IF 'A"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Empty(result.Lines);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-003", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Illegal string: the string literal is unterminated.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void If1HoldsInPassOneOnly(int pass, bool expected)
    {
        var input = new[]
        {
            TextLine(1, "$IF1"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, pass, new StubResolver());

        Assert.Equal(new[] { expected ? "LD A,0" : "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void If2HoldsInPassTwoOnly(int pass, bool expected)
    {
        var input = new[]
        {
            TextLine(1, "$IF2"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, pass, new StubResolver());

        Assert.Equal(new[] { expected ? "LD A,0" : "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void OperandsOnBranchDirectivesAreIgnored()
    {
        var input = new[]
        {
            TextLine(1, "$IF1 GARBAGE"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE JUNK"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF JUNK")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD A,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void NestedBlocksTrackEachLevel()
    {
        var input = new[]
        {
            TextLine(1, "$IF 1"),
            TextLine(2, "$IF 0"),
            TextLine(3, "LD A,0"),
            TextLine(4, "$ELSE"),
            TextLine(5, "LD B,0"),
            TextLine(6, "$ENDIF"),
            TextLine(7, "$ELSE"),
            TextLine(8, "LD C,0"),
            TextLine(9, "$ENDIF"),
            TextLine(10, "RET")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD B,0", "RET" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void SkippedRegionsSkipEvaluation()
    {
        var input = new[]
        {
            TextLine(1, "$IF 0"),
            TextLine(2, "$IF 'unterminated"),
            TextLine(3, "$IF A ="),
            TextLine(4, "$ENDIF"),
            TextLine(5, "$ENDIF"),
            TextLine(6, "$ELSE"),
            TextLine(7, "LD A,0"),
            TextLine(8, "$ENDIF")
        };
        var evaluator = new RecordingEvaluator(CreateEvaluator());

        var result = CreateFilter().Filter(
            input,
            evaluator,
            new ConditionalFilterContext(1, 0, new StubResolver()));

        Assert.Equal(new[] { "LD A,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(1, evaluator.Calls);
    }

    [Fact]
    public void StrayElseReportsMissingIfAtItsHead()
    {
        var input = new[]
        {
            TextLine(1, "LD A,0"),
            TextLine(2, "$ELSE", column: 9)
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD A,0" }, OutputTexts(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CND-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Missing $IF: $ELSE has no open $IF.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 2, 9), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void StrayEndifReportsMissingIf()
    {
        var input = new[] { TextLine(4, "$ENDIF") };

        var result = Run(input, 1, new StubResolver());

        Assert.Empty(result.Lines);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CND-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Missing $IF: $ENDIF has no open $IF.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 4, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void DuplicateElseReportsMissingIfAndStaysInTheElseBranch()
    {
        var input = new[]
        {
            TextLine(1, "$IF 0"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ELSE"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ELSE"),
            TextLine(6, "LD C,0"),
            TextLine(7, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD B,0", "LD C,0" }, OutputTexts(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CND-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("Missing $IF: $ELSE appears twice in one $IF block.", diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 5, 1), diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void UnclosedBlocksReportMissingEndifAtTheirOpenersInnermostFirst()
    {
        var input = new[]
        {
            TextLine(2, "$IF1"),
            TextLine(5, "$IF 1", column: 5),
            TextLine(6, "LD A,0")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD A,0" }, OutputTexts(result));
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Equal("OHM-CND-001", result.Diagnostics[0].Diagnostic.Code.Value);
        Assert.Equal("Missing $ENDIF: the $IF block has no $ENDIF.", result.Diagnostics[0].Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 5, 5), result.Diagnostics[0].Diagnostic.Location);
        Assert.Equal(input[1].Provenance, result.Diagnostics[0].Provenance);
        Assert.Equal("Missing $ENDIF: the $IF1 block has no $ENDIF.", result.Diagnostics[1].Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 2, 1), result.Diagnostics[1].Diagnostic.Location);
        Assert.Equal(input[0].Provenance, result.Diagnostics[1].Provenance);
    }

    [Fact]
    public void NestingAtTheRaisedLimitFiltersCleanly()
    {
        var input = new List<ExpandedLineNode>();
        for (var line = 1; line <= ConditionalLimits.MaxIfNesting; line++)
        {
            input.Add(TextLine(line, "$IF 1"));
        }

        input.Add(TextLine(ConditionalLimits.MaxIfNesting + 1, "DB 7"));
        for (var line = ConditionalLimits.MaxIfNesting + 2; line <= 2 * ConditionalLimits.MaxIfNesting + 1; line++)
        {
            input.Add(TextLine(line, "$ENDIF"));
        }

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "DB 7" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void NestingPastTheRaisedLimitSkipsTheBrokenBlock()
    {
        var input = new List<ExpandedLineNode>();
        for (var line = 1; line <= ConditionalLimits.MaxIfNesting + 1; line++)
        {
            input.Add(TextLine(line, "$IF 1"));
        }

        input.Add(TextLine(ConditionalLimits.MaxIfNesting + 2, "DB 7"));
        input.Add(TextLine(ConditionalLimits.MaxIfNesting + 3, "$ELSE"));
        input.Add(TextLine(ConditionalLimits.MaxIfNesting + 4, "DB 8"));
        for (var line = ConditionalLimits.MaxIfNesting + 5; line <= 2 * ConditionalLimits.MaxIfNesting + 5; line++)
        {
            input.Add(TextLine(line, "$ENDIF"));
        }

        var result = Run(input, 1, new StubResolver());

        Assert.Empty(result.Lines);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CND-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal("$IF nesting overflow!: $IF nesting exceeds 128 levels.", diagnostic.Diagnostic.Message);
        Assert.Equal(
            new SourceLocation("main", ConditionalLimits.MaxIfNesting + 1, 1),
            diagnostic.Diagnostic.Location);
    }

    [Fact]
    public void OverflowFiresInsideSkippedRegions()
    {
        var input = new List<ExpandedLineNode> { TextLine(1, "$IF 0") };
        for (var line = 2; line <= ConditionalLimits.MaxIfNesting + 3; line++)
        {
            input.Add(TextLine(line, "$IF 1"));
        }

        for (var line = ConditionalLimits.MaxIfNesting + 4; line <= 2 * ConditionalLimits.MaxIfNesting + 6; line++)
        {
            input.Add(TextLine(line, "$ENDIF"));
        }

        var result = Run(input, 1, new StubResolver());

        Assert.Empty(result.Lines);
        Assert.Equal(3, result.Diagnostics.Count);
        foreach (var diagnostic in result.Diagnostics)
        {
            Assert.Equal("OHM-CND-001", diagnostic.Diagnostic.Code.Value);
            Assert.Equal("$IF nesting overflow!: $IF nesting exceeds 128 levels.", diagnostic.Diagnostic.Message);
        }
    }

    [Fact]
    public void SharedLineDirectivesReportMultiStatementAndPassThrough()
    {
        var input = new[]
        {
            SharedLine(1, "NOP", 1, "$ELSE", 6),
            TextLine(2, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Single(result.Lines);
        Assert.Same(input[0], result.Lines[0]);
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Equal("OHM-SYN-007", result.Diagnostics[0].Diagnostic.Code.Value);
        Assert.Equal("Multi S. error: '$ELSE' must stand alone on its line.", result.Diagnostics[0].Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 1, 6), result.Diagnostics[0].Diagnostic.Location);
        Assert.Equal("OHM-CND-001", result.Diagnostics[1].Diagnostic.Code.Value);
        Assert.Equal("Missing $IF: $ENDIF has no open $IF.", result.Diagnostics[1].Diagnostic.Message);
    }

    [Fact]
    public void SharedLineDirectivesStaySilentInsideSkippedRegions()
    {
        var input = new[]
        {
            TextLine(1, "$IF 0"),
            SharedLine(2, "NOP", 1, "$ELSE", 6),
            TextLine(3, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Empty(result.Lines);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void DirectiveSymbolsSurviveAsLabelOnlyLines()
    {
        var input = new[]
        {
            TextLine(1, "$IF 1", symbol: "LOOP", comment: "taken"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(2, result.Lines.Count);
        var preserved = result.Lines[0].Line;
        Assert.Equal("LOOP", preserved.Symbol);
        Assert.Empty(preserved.Statements);
        Assert.Equal("taken", preserved.Comment);
        Assert.Equal(string.Empty, preserved.OriginalText);
        Assert.Equal(new SourceLocation("main", 1, 1), preserved.Location);
        Assert.Equal(input[0].Provenance, result.Lines[0].Provenance);
        Assert.Same(input[1], result.Lines[1]);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void DirectiveSymbolsInSkippedRegionsAreDropped()
    {
        var input = new[]
        {
            TextLine(1, "$IF 0"),
            TextLine(2, "GONE: LD A,0"),
            TextLine(3, "$ELSE", symbol: "LBL"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void DirectiveCommentsWithoutSymbolsAreDropped()
    {
        var input = new[]
        {
            TextLine(1, "$IF 1", comment: "hello"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$ENDIF")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Same(input[1], Assert.Single(result.Lines));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void MatchingIgnoresAsciiCase()
    {
        var input = new[]
        {
            TextLine(1, "$if 0"),
            TextLine(2, "LD A,0"),
            TextLine(3, "$else"),
            TextLine(4, "LD B,0"),
            TextLine(5, "$EndIf")
        };

        var result = Run(input, 1, new StubResolver());

        Assert.Equal(new[] { "LD B,0" }, OutputTexts(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void DiagnosticsCarryTheIncomingProvenanceChain()
    {
        var line = LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("$ENDIF", 1) },
            null,
            new SourceLocation("inc", 7, 1),
            "$ENDIF");
        var chained = ExpandedLineNode.FromParts(
            line,
            LineProvenance.FromOrigin(new SourceLocation("inc", 7, 1)).WithInclude(
                IncludeFrame.FromParts(new SourceLocation("main", 2, 1), "inc")));

        var result = Run(new[] { chained }, 1, new StubResolver());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-CND-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(new SourceLocation("inc", 7, 1), diagnostic.Diagnostic.Location);
        Assert.Equal(chained.Provenance, diagnostic.Provenance);
        Assert.True(diagnostic.Provenance.HasIncludes);
    }

    private static ConditionalFilterResult Run(
        IReadOnlyList<ExpandedLineNode> lines,
        int pass,
        StubResolver resolver) =>
        CreateFilter().Filter(lines, CreateEvaluator(), new ConditionalFilterContext(pass, 0, resolver));

    private static string[] OutputTexts(ConditionalFilterResult result)
    {
        var texts = new string[result.Lines.Count];
        for (var index = 0; index < result.Lines.Count; index++)
        {
            texts[index] = result.Lines[index].Line.Statements.Count == 0
                ? string.Concat(result.Lines[index].Line.Symbol, ":")
                : result.Lines[index].Line.Statements[0].Text;
        }

        return texts;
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

    private static IConditionalFilter CreateFilter()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IConditionalFilter>();
    }

    private static IExpressionEvaluator CreateEvaluator()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IExpressionEvaluator>();
    }

    private sealed class StubResolver : ISymbolResolver
    {
        private readonly Dictionary<string, ExpressionValue> _values = new(StringComparer.Ordinal);

        public int Calls { get; private set; }

        public void Define(string name, uint value) => _values[name] = ExpressionValue.Resolved(value);

        public void Fail(string name, Error error) => _values[name] = ExpressionValue.Failure(error);

        public ExpressionValue ResolveSymbol(string name)
        {
            Calls++;
            return _values.TryGetValue(name, out var value) ? value : ExpressionValue.Unresolved();
        }
    }

    private sealed class RecordingEvaluator : IExpressionEvaluator
    {
        private readonly IExpressionEvaluator _inner;

        public RecordingEvaluator(IExpressionEvaluator inner)
        {
            _inner = inner;
        }

        public int Calls { get; private set; }

        public ExpressionValue Evaluate(ExpressionNode node, ExpressionEvaluationContext context)
        {
            Calls++;
            return _inner.Evaluate(node, context);
        }
    }
}
