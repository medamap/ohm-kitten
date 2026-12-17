using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class MacroExpanderTests
{
    [Fact]
    public void AddSyntaxRegistersOneResolvableMacroExpander()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IMacroExpander));

        using var provider = services.BuildServiceProvider();
        var expander = provider.GetRequiredService<IMacroExpander>();

        var result = expander.Expand(
            ParseLines(" NOP"),
            new SymbolsNamer());

        Assert.True(result.IsValid);
        Assert.Single(result.Lines);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var expander = CreateExpander();

        Assert.Throws<ArgumentNullException>(() => expander.Expand(null!, new SymbolsNamer()));
        Assert.Throws<ArgumentNullException>(() => expander.Expand(ParseLines(" NOP"), null!));
        Assert.Throws<ArgumentException>(() => expander.Expand(new List<ExpandedLineNode> { null! }, new SymbolsNamer()));
    }

    [Fact]
    public void EmptyInputIsClean()
    {
        var result = CreateExpander().Expand(new List<ExpandedLineNode>(), new SymbolsNamer());

        Assert.Empty(result.Lines);
        Assert.Empty(result.Diagnostics);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void LinesWithoutMacrosPassThroughIdentical()
    {
        var lines = ParseLines("START: LD A,1", " NOP ; done", "; only", string.Empty);

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Equal(lines.Count, result.Lines.Count);
        for (var index = 0; index < lines.Count; index++)
        {
            Assert.Same(lines[index], result.Lines[index]);
        }

        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void UndefinedHeadPassesThrough()
    {
        var lines = ParseLines(" BAR 1");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Same(lines[0], Assert.Single(result.Lines));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void SimpleCallExpandsBodyAndConsumesDefinition()
    {
        var lines = ParseLines(
            "FOO: MACRO",
            " LD A,%1",
            " RET",
            " ENDM",
            " FOO 5",
            " NOP");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, result.Lines.Count);
        Assert.Equal("LD A,5", SingleStatement(result.Lines[0]));
        Assert.Equal("RET", SingleStatement(result.Lines[1]));
        Assert.Same(lines[5], result.Lines[2]);

        var first = result.Lines[0];
        Assert.Equal(new SourceLocation("main", 2, 1), first.Line.Location);
        Assert.Equal(" LD A,%1", first.Line.OriginalText);
        Assert.Equal(new SourceLocation("main", 5, 1), first.Provenance.Origin);
        Assert.Equal(new SourceLocation("main", 5, 1), first.Provenance.CallSite);
        Assert.Equal(new SourceLocation("main", 2, 1), first.Provenance.DefinitionSite);
        var frame = Assert.Single(first.Provenance.ExpansionChain);
        Assert.Equal(ExpansionKind.Macro, frame.Kind);
        Assert.Equal("FOO", frame.Name);
        Assert.Equal(new ExpansionId(1), frame.ExpansionId);
        Assert.Equal(new MacroDefinitionId(1), frame.DefinitionId);
        Assert.Equal(new SourceLocation("main", 5, 1), frame.CallLocation);
        Assert.Equal(new SourceLocation("main", 2, 1), frame.DefinitionLocation);
    }

    [Fact]
    public void CallsMatchAsciiCaseInsensitively()
    {
        var lines = ParseLines("Foo: MACRO", " NOP", " ENDM", " fOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void ForwardReferenceResolves()
    {
        var lines = ParseLines(" FOO", "FOO: MACRO", " NOP", " ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void RedefinitionLastWinsEverywhere()
    {
        var lines = ParseLines(
            "FOO: MACRO",
            " NOP",
            " ENDM",
            " FOO",
            "FOO: MACRO",
            " RET",
            " ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void MissingActualSubstitutesEmpty()
    {
        var lines = ParseLines("FOO: MACRO", " LD A,%1", " LD B,%2", " ENDM", " FOO 7");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("LD A,7", SingleStatement(result.Lines[0]));
        Assert.Equal("LD B,", SingleStatement(result.Lines[1]));
    }

    [Fact]
    public void TenthParameterIsPercentZero()
    {
        var lines = ParseLines(
            "FOO: MACRO",
            " DB %1,%2,%3,%4,%5,%6,%7,%8,%9,%0",
            " ENDM",
            " FOO 1,2,3,4,5,6,7,8,9,Z");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("DB 1,2,3,4,5,6,7,8,9,Z", SingleStatement(Assert.Single(result.Lines)));
    }

    [Theory]
    [InlineData("DB %%1", "DB %1")]
    [InlineData("DB %X", "DB %X")]
    [InlineData("DB %", "DB %")]
    [InlineData("DB A%", "DB A%")]
    public void PercentPunctuationStaysLiteral(string body, string expected)
    {
        var lines = ParseLines("FOO: MACRO", string.Concat(" ", body), " ENDM", " FOO 9");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(expected, SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void ActualsSplitOutsideQuotes()
    {
        var lines = ParseLines("FOO: MACRO", " DB %1", " DB %2", " ENDM", " FOO 'A,B',C");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("DB 'A,B'", SingleStatement(result.Lines[0]));
        Assert.Equal("DB C", SingleStatement(result.Lines[1]));
    }

    [Fact]
    public void SubstitutedActualsAreNeverRescanned()
    {
        var lines = ParseLines("FOO: MACRO", " DB %1", " ENDM", " FOO %1");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("DB %1", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void SubstitutedCallIsHonored()
    {
        var lines = ParseLines(
            "BAR: MACRO",
            " RET",
            " ENDM",
            "FOO: MACRO",
            " %1",
            " ENDM",
            " FOO BAR");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        var emitted = Assert.Single(result.Lines);
        Assert.Equal("RET", SingleStatement(emitted));
        Assert.Equal(2, emitted.Provenance.ExpansionChain.Count);
        Assert.Equal("FOO", emitted.Provenance.ExpansionChain[0].Name);
        Assert.Equal("BAR", emitted.Provenance.ExpansionChain[1].Name);
    }

    [Fact]
    public void MacroWithoutSymbolReportsAndSkipsItsRegion()
    {
        var lines = ParseLines(" MACRO", " NOP", " ENDM", " RET");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("line-head symbol", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Provenance.Origin);
        Assert.False(diagnostic.Provenance.HasExpansions);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void MacroWithOperandReportsAndSkipsItsRegion()
    {
        var lines = ParseLines("FOO: MACRO BAR", " NOP", " ENDM", " RET");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("takes no operands", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Theory]
    [InlineData(" ENDM")]
    [InlineData(" EXITM")]
    public void StrayEndReportsAndDrops(string text)
    {
        var lines = ParseLines(text, " NOP");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Theory]
    [InlineData("LOOP: ENDM")]
    [InlineData("LOOP: EXITM")]
    public void StrayEndWithSymbolKeepsTheLabel(string text)
    {
        var lines = ParseLines(text);

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Equal("OHM-SYN-001", Assert.Single(result.Diagnostics).Diagnostic.Code.Value);
        var label = Assert.Single(result.Lines);
        Assert.Equal("LOOP", label.Line.Symbol);
        Assert.Empty(label.Line.Statements);
        Assert.Equal(new SourceLocation("main", 1, 1), label.Line.Location);
        Assert.False(label.Provenance.HasExpansions);
    }

    [Fact]
    public void UnclosedMacroReportsMissingEndmAndDiscards()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-001", diagnostic.Diagnostic.Code.Value);
        Assert.StartsWith("Missing ENDM", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void NestedMacroIsDroppedWithOneDiagnostic()
    {
        var lines = ParseLines(
            "FOO: MACRO",
            " NOP",
            "BAR: MACRO",
            " RET",
            " ENDM",
            " LD A,1",
            " ENDM",
            " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("nested MACRO", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(new SourceLocation("main", 3, 1), diagnostic.Diagnostic.Location);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("NOP", SingleStatement(result.Lines[0]));
        Assert.Equal("LD A,1", SingleStatement(result.Lines[1]));
    }

    [Theory]
    [InlineData("REPT")]
    [InlineData("endm")]
    public void ReservedDirectiveNameIsRejected(string name)
    {
        var lines = ParseLines(string.Concat(name, ": MACRO"), " NOP", " ENDM", " NOP");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("reserved directive name", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void DollarLedNameIsRejected()
    {
        var header = LineNode.FromParts(
            "$F",
            new[] { StatementNode.FromText("MACRO", 5) },
            null,
            new SourceLocation("main", 1, 1),
            "$F: MACRO");
        var lines = new List<ExpandedLineNode>
        {
            ExpandedLineNode.FromDirectLine(header),
            ExpandedLineNode.FromDirectLine(LineNode.FromParts(
                null,
                new[] { StatementNode.FromText("NOP", 2) },
                null,
                new SourceLocation("main", 2, 1),
                " NOP")),
            ExpandedLineNode.FromDirectLine(LineNode.FromParts(
                null,
                new[] { StatementNode.FromText("ENDM", 2) },
                null,
                new SourceLocation("main", 3, 1),
                " ENDM")),
            ExpandedLineNode.FromDirectLine(LineNode.FromParts(
                null,
                new[] { StatementNode.FromText("NOP", 2) },
                null,
                new SourceLocation("main", 4, 1),
                " NOP"))
        };

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("$-command frame", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void InvalidSymbolNameIsRejected()
    {
        var header = LineNode.FromParts(
            "9X",
            new[] { StatementNode.FromText("MACRO", 5) },
            null,
            new SourceLocation("main", 1, 1),
            "9X: MACRO");
        var lines = new List<ExpandedLineNode>
        {
            ExpandedLineNode.FromDirectLine(header),
            ExpandedLineNode.FromDirectLine(LineNode.FromParts(
                null,
                new[] { StatementNode.FromText("NOP", 2) },
                null,
                new SourceLocation("main", 2, 1),
                " NOP")),
            ExpandedLineNode.FromDirectLine(LineNode.FromParts(
                null,
                new[] { StatementNode.FromText("ENDM", 2) },
                null,
                new SourceLocation("main", 3, 1),
                " ENDM"))
        };

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Diagnostic.Code.Value);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void CallSymbolAttachesToTheFirstLine()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " RET", " ENDM", "LOOP: FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("LOOP", result.Lines[0].Line.Symbol);
        Assert.Equal("NOP", SingleStatement(result.Lines[0]));
        Assert.Null(result.Lines[1].Line.Symbol);
    }

    [Fact]
    public void CallSymbolConflictingWithBodyPrependsALabelLine()
    {
        var lines = ParseLines("FOO: MACRO", "INNER: NOP", " ENDM", "LOOP: FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        var label = result.Lines[0];
        Assert.Equal("LOOP", label.Line.Symbol);
        Assert.Empty(label.Line.Statements);
        Assert.Equal(new SourceLocation("main", 4, 1), label.Line.Location);
        Assert.False(label.Provenance.HasExpansions);
        Assert.Equal("INNER", result.Lines[1].Line.Symbol);
    }

    [Fact]
    public void CallCommentJoinsTheFirstLineComment()
    {
        var lines = ParseLines("FOO: MACRO", " NOP ; body", " ENDM", " FOO ; call");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(" call  body", Assert.Single(result.Lines).Line.Comment);
    }

    [Fact]
    public void EmptyExpansionWithSymbolEmitsALabelLine()
    {
        var lines = ParseLines("FOO: MACRO", " ENDM", "LOOP: FOO 1 ; keep");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        var label = Assert.Single(result.Lines);
        Assert.Equal("LOOP", label.Line.Symbol);
        Assert.Empty(label.Line.Statements);
        Assert.Equal(" keep", label.Line.Comment);
        Assert.Equal(new SourceLocation("main", 3, 1), label.Line.Location);
        Assert.False(label.Provenance.HasExpansions);
    }

    [Fact]
    public void EmptyExpansionWithCommentOnlyEmitsACommentLine()
    {
        var lines = ParseLines("FOO: MACRO", " ENDM", " FOO ; keep");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        var comment = Assert.Single(result.Lines);
        Assert.Null(comment.Line.Symbol);
        Assert.Empty(comment.Line.Statements);
        Assert.Equal(" keep", comment.Line.Comment);
    }

    [Fact]
    public void EmptyExpansionWithoutAttachmentsEmitsNothing()
    {
        var lines = ParseLines("FOO: MACRO", " ENDM", " FOO", " NOP");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void MultiStatementCallReportsAndPassesThrough()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " ENDM", "FOO 1 : RET");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-007", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("macro call", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(new SourceLocation("main", 4, 9), diagnostic.Diagnostic.Location);
        Assert.Same(lines[3], Assert.Single(result.Lines));
    }

    [Fact]
    public void MultiStatementDirectiveReportsAndPassesThrough()
    {
        var lines = ParseLines("REPT 2 : NOP", " NOP", " ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Equal(2, result.Lines.Count);
        Assert.Same(lines[0], result.Lines[0]);
        Assert.Same(lines[1], result.Lines[1]);
        var diagnostics = result.Diagnostics;
        Assert.Equal(2, diagnostics.Count);
        Assert.Equal("OHM-SYN-007", diagnostics[0].Diagnostic.Code.Value);
        Assert.Equal("OHM-SYN-001", diagnostics[1].Diagnostic.Code.Value);
    }

    [Fact]
    public void LocalsRewriteThroughThePort()
    {
        var lines = ParseLines("FOO: MACRO", "?1: LD A,1", " JP ?1", " ENDM", " FOO");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("..1", result.Lines[0].Line.Symbol);
        Assert.Equal("JP ..1", SingleStatement(result.Lines[1]));
        Assert.Equal(2, namer.Calls.Count);
        Assert.Equal(new MacroDefinitionId(1), namer.Calls[0].DefinitionId);
        Assert.Equal(new ExpansionId(1), namer.Calls[0].ExpansionId);
        Assert.Equal("?1", namer.Calls[0].LocalName);
        Assert.Equal(namer.Calls[0], namer.Calls[1]);
    }

    [Fact]
    public void TwoCallsTakeDistinctExpansionIds()
    {
        var lines = ParseLines("FOO: MACRO", "?1: NOP", " ENDM", " FOO", " FOO");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(2, namer.Calls.Count);
        Assert.Equal(namer.Calls[0].DefinitionId, namer.Calls[1].DefinitionId);
        Assert.NotEqual(namer.Calls[0].ExpansionId, namer.Calls[1].ExpansionId);
        Assert.NotEqual(
            result.Lines[0].Provenance.InnermostExpansion!.ExpansionId,
            result.Lines[1].Provenance.InnermostExpansion!.ExpansionId);
    }

    [Fact]
    public void TopLevelQuestionMarkStaysUntouched()
    {
        var lines = ParseLines("?1: NOP");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Same(lines[0], Assert.Single(result.Lines));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void LiteralDotDotInBodyStaysUntouched()
    {
        var lines = ParseLines("FOO: MACRO", "..1: NOP", " ENDM", " FOO");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal("..1", Assert.Single(result.Lines).Line.Symbol);
        Assert.Empty(namer.Calls);
    }

    [Fact]
    public void RepeatBasic()
    {
        var lines = ParseLines(" REPT 3", " NOP", " ENDM");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, result.Lines.Count);
        for (var index = 0; index < 3; index++)
        {
            Assert.Equal("NOP", SingleStatement(result.Lines[index]));
            var frame = Assert.Single(result.Lines[index].Provenance.ExpansionChain);
            Assert.Equal(ExpansionKind.Repeat, frame.Kind);
            Assert.Equal(string.Empty, frame.Name);
            Assert.Equal(new ExpansionId(index + 1), frame.ExpansionId);
            Assert.Equal(new SourceLocation("main", 1, 1), frame.CallLocation);
            Assert.Equal(new SourceLocation("main", 2, 1), frame.DefinitionLocation);
        }

        var first = result.Lines[0].Provenance.InnermostExpansion!;
        var second = result.Lines[1].Provenance.InnermostExpansion!;
        Assert.Equal(first.DefinitionId, second.DefinitionId);
        Assert.Empty(namer.Calls);
    }

    [Fact]
    public void RepeatZeroSkipsSilently()
    {
        var lines = ParseLines(" REPT 0", " NOP", " ENDM", " RET");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void RepeatZeroWithSymbolKeepsTheLabel()
    {
        var lines = ParseLines("LOOP: REPT 0", " NOP", " ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        var label = Assert.Single(result.Lines);
        Assert.Equal("LOOP", label.Line.Symbol);
        Assert.Empty(label.Line.Statements);
    }

    [Theory]
    [InlineData(" REPT X")]
    [InlineData(" REPT")]
    [InlineData(" REPT -1")]
    [InlineData(" REPT 1,2")]
    [InlineData(" REPT %1")]
    public void RepeatBadCountReportsAndSkips(string text)
    {
        var lines = ParseLines(text, " NOP", " ENDM", " RET");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-004", diagnostic.Diagnostic.Code.Value);
        Assert.StartsWith("Illegal expression", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void RepeatTooBigReportsWorkOverflowAndSkips()
    {
        var lines = ParseLines(" REPT 257", " NOP", " ENDM", " RET");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Diagnostic.Code.Value);
        Assert.StartsWith("ﾏｸﾛﾜｰｸ overflow!", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void RepeatUnclosedReportsMissingEndm()
    {
        var lines = ParseLines(" REPT 2", " NOP");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(new SourceLocation("main", 1, 1), diagnostic.Diagnostic.Location);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void NestedRepeatExpandsInnermost()
    {
        var lines = ParseLines(" REPT 2", " REPT 2", " NOP", " ENDM", " ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(4, result.Lines.Count);
        for (var index = 0; index < 4; index++)
        {
            Assert.Equal("NOP", SingleStatement(result.Lines[index]));
            Assert.Equal(2, result.Lines[index].Provenance.ExpansionChain.Count);
        }
    }

    [Fact]
    public void RepeatInsideMacroTakesParamCount()
    {
        var lines = ParseLines("FOO: MACRO", " REPT %1", " NOP", " ENDM", " ENDM", " FOO 2");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        for (var index = 0; index < 2; index++)
        {
            var chain = result.Lines[index].Provenance.ExpansionChain;
            Assert.Equal(2, chain.Count);
            Assert.Equal(ExpansionKind.Macro, chain[0].Kind);
            Assert.Equal("FOO", chain[0].Name);
            Assert.Equal(ExpansionKind.Repeat, chain[1].Kind);
        }

        Assert.NotEqual(
            result.Lines[0].Provenance.InnermostExpansion!.ExpansionId,
            result.Lines[1].Provenance.InnermostExpansion!.ExpansionId);
    }

    [Fact]
    public void MacroCallInsideRepeatExpandsPerIteration()
    {
        var lines = ParseLines("BAR: MACRO", " RET", " ENDM", " REPT 2", " BAR", " ENDM");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        for (var index = 0; index < 2; index++)
        {
            var chain = result.Lines[index].Provenance.ExpansionChain;
            Assert.Equal(2, chain.Count);
            Assert.Equal(ExpansionKind.Repeat, chain[0].Kind);
            Assert.Equal(ExpansionKind.Macro, chain[1].Kind);
            Assert.Equal("BAR", chain[1].Name);
        }

        Assert.NotEqual(
            result.Lines[0].Provenance.InnermostExpansion!.ExpansionId,
            result.Lines[1].Provenance.InnermostExpansion!.ExpansionId);
    }

    [Fact]
    public void RepeatIterationsKeyLocalsSeparately()
    {
        var lines = ParseLines(" REPT 2", "?1: NOP", " ENDM");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("..1", result.Lines[0].Line.Symbol);
        Assert.Equal("..1", result.Lines[1].Line.Symbol);
        Assert.Equal(2, namer.Calls.Count);
        Assert.Equal(namer.Calls[0].DefinitionId, namer.Calls[1].DefinitionId);
        Assert.NotEqual(namer.Calls[0].ExpansionId, namer.Calls[1].ExpansionId);
    }

    [Fact]
    public void RepeatInsideMacroKeysLocalsPerIteration()
    {
        var lines = ParseLines("FOO: MACRO", " REPT 2", "?1: NOP", " ENDM", " ENDM", " FOO");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(2, namer.Calls.Count);
        Assert.Equal(namer.Calls[0].DefinitionId, namer.Calls[1].DefinitionId);
        Assert.NotEqual(namer.Calls[0].ExpansionId, namer.Calls[1].ExpansionId);
        var macroFrame = result.Lines[0].Provenance.ExpansionChain[0];
        Assert.NotEqual(macroFrame.DefinitionId, namer.Calls[0].DefinitionId);
        Assert.Equal(
            result.Lines[0].Provenance.InnermostExpansion!.DefinitionId,
            namer.Calls[0].DefinitionId);
    }

    [Fact]
    public void RepeatSymbolAttachesToTheFirstLine()
    {
        var lines = ParseLines("LOOP: REPT 2", " NOP", " ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("LOOP", result.Lines[0].Line.Symbol);
        Assert.Null(result.Lines[1].Line.Symbol);
    }

    [Fact]
    public void ExitmEndsTheMacro()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " EXITM", " RET", " ENDM", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void ExitmEndsTheRepeat()
    {
        var lines = ParseLines(" REPT 3", " NOP", " EXITM", " RET", " ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void ExitmEndsOnlyTheInnermostScope()
    {
        var lines = ParseLines(
            "FOO: MACRO",
            " REPT 5",
            " NOP",
            " EXITM",
            " ENDM",
            " RET",
            " ENDM",
            " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("NOP", SingleStatement(result.Lines[0]));
        Assert.Equal("RET", SingleStatement(result.Lines[1]));
    }

    [Fact]
    public void ExitmOperandsAreIgnored()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " EXITM later", " RET", " ENDM", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void EndmOperandsAreIgnored()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " ENDM trailing", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void HeaderCommentEmitsACommentLine()
    {
        var lines = ParseLines("FOO: MACRO ; make foo", " NOP", " ENDM", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        var comment = result.Lines[0];
        Assert.Null(comment.Line.Symbol);
        Assert.Empty(comment.Line.Statements);
        Assert.Equal(" make foo", comment.Line.Comment);
        Assert.Equal(new SourceLocation("main", 1, 1), comment.Line.Location);
        Assert.False(comment.Provenance.HasExpansions);
        Assert.Equal("NOP", SingleStatement(result.Lines[1]));
    }

    [Fact]
    public void SubstitutedEndmReportsWithBothSidesReachable()
    {
        var lines = ParseLines("FOO: MACRO", " %1", " RET", " ENDM", " FOO ENDM");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(new SourceLocation("main", 2, 1), diagnostic.Diagnostic.Location);
        Assert.Equal(new SourceLocation("main", 5, 1), diagnostic.Provenance.CallSite);
        Assert.Equal(new SourceLocation("main", 2, 1), diagnostic.Provenance.DefinitionSite);
        Assert.Equal("FOO", diagnostic.Provenance.InnermostExpansion!.Name);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void SubstitutedMacroDropsOnlyItsLine()
    {
        var lines = ParseLines("FOO: MACRO", " %1", " RET", " ENDM", " FOO MACRO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("nested MACRO", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("RET", SingleStatement(Assert.Single(result.Lines)));
    }

    [Theory]
    [InlineData("EXITM")]
    [InlineData("ENDM")]
    [InlineData("REPT 2")]
    [InlineData("MACRO")]
    public void MultiStatementDirectiveInBodyReportsAndEmitsOrdinary(string head)
    {
        var lines = ParseLines(
            "FOO: MACRO",
            string.Concat(" ", head, " : NOP"),
            " RET",
            " ENDM",
            " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Equal("OHM-SYN-007", Assert.Single(result.Diagnostics).Diagnostic.Code.Value);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(2, result.Lines[0].Line.Statements.Count);
        Assert.True(result.Lines[0].Provenance.HasExpansions);
        Assert.Equal("RET", SingleStatement(result.Lines[1]));
    }

    [Fact]
    public void BlankAfterSubstitutionEmitsAnEmptyLine()
    {
        var lines = ParseLines("FOO: MACRO", " %1", " RET", " ENDM", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Empty(result.Lines[0].Line.Statements);
        Assert.Null(result.Lines[0].Line.Symbol);
        Assert.True(result.Lines[0].Provenance.HasExpansions);
        Assert.Equal("RET", SingleStatement(result.Lines[1]));
    }

    [Fact]
    public void StatementColumnsSurviveSubstitution()
    {
        var lines = ParseLines("FOO: MACRO", " LD A,%1", " ENDM", " FOO 9");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            lines[1].Line.Statements[0].Column,
            Assert.Single(result.Lines).Line.Statements[0].Column);
    }

    [Fact]
    public void BodyCommentsTravelVerbatim()
    {
        var lines = ParseLines("FOO: MACRO", " NOP ; %1 ?1", " ENDM", " FOO 9");
        var namer = new SymbolsNamer();

        var result = CreateExpander().Expand(lines, namer);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(" %1 ?1", Assert.Single(result.Lines).Line.Comment);
        Assert.Empty(namer.Calls);
    }

    [Fact]
    public void SelfRecursionWithSameArgsReportsCycleImmediately()
    {
        var lines = ParseLines("FOO: MACRO", " FOO", " ENDM", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-003", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(
            "Macro cycle detected: FOO at main:4:1 -> FOO at main:2:1"
            + " repeats an in-progress expansion with identical arguments.",
            diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 2, 1), diagnostic.Diagnostic.Location);
        Assert.Equal("FOO", Assert.Single(diagnostic.Provenance.ExpansionChain).Name);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void MutualRecursionWithSameArgsReportsCycle()
    {
        var lines = ParseLines(
            "AA: MACRO",
            " BB",
            " ENDM",
            "BB: MACRO",
            " AA",
            " ENDM",
            " AA");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-003", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(
            "Macro cycle detected: AA at main:7:1 -> BB at main:2:1 -> AA at main:5:1"
            + " repeats an in-progress expansion with identical arguments.",
            diagnostic.Diagnostic.Message);
        Assert.Equal(new SourceLocation("main", 5, 1), diagnostic.Diagnostic.Location);
        Assert.Equal(2, diagnostic.Provenance.ExpansionChain.Count);
        Assert.Equal("AA", diagnostic.Provenance.ExpansionChain[0].Name);
        Assert.Equal("BB", diagnostic.Provenance.ExpansionChain[1].Name);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void CycleIgnoresSurroundingBlanksInArgs()
    {
        var lines = ParseLines("FOO: MACRO", " FOO   %1", " ENDM", " FOO 1");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-003", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(
            "Macro cycle detected: FOO at main:4:1 -> FOO at main:2:1"
            + " repeats an in-progress expansion with identical arguments.",
            diagnostic.Diagnostic.Message);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void CycleKeyDistinguishesArgsByExactText()
    {
        var lines = ParseLines("FOO: MACRO", " FOO A", " ENDM", " FOO a");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-003", diagnostic.Diagnostic.Code.Value);
        Assert.Equal(
            "Macro cycle detected: FOO at main:4:1 -> FOO at main:2:1 -> FOO at main:2:1"
            + " repeats an in-progress expansion with identical arguments.",
            diagnostic.Diagnostic.Message);
        Assert.Equal(2, diagnostic.Provenance.ExpansionChain.Count);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void ChangingArgsRecursionReachesDepthLimitWithoutCycle()
    {
        var lines = ParseLines("FOO: MACRO", " FOO %1X", " ENDM", " FOO A");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("nesting", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(MacroLimits.MaxExpansionNesting, diagnostic.Provenance.ExpansionChain.Count);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void RepeatedSequentialCallsWithSameArgsAreNotCycles()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " ENDM", " FOO", " FOO");

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("NOP", SingleStatement(result.Lines[0]));
        Assert.Equal("NOP", SingleStatement(result.Lines[1]));
    }

    [Fact]
    public void MaxNestingDistinctCallsExpandCleanly()
    {
        var texts = new List<string>();
        for (var level = 1; level <= MacroLimits.MaxExpansionNesting; level++)
        {
            texts.Add(string.Concat("M", level.ToString(), ": MACRO"));
            texts.Add(level == MacroLimits.MaxExpansionNesting ? " NOP" : string.Concat(" M", (level + 1).ToString()));
            texts.Add(" ENDM");
        }

        texts.Add(" M1");
        var array = texts.ToArray();
        var lines = ParseLines(array);

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        var emitted = Assert.Single(result.Lines);
        Assert.Equal("NOP", SingleStatement(emitted));
        Assert.Equal(MacroLimits.MaxExpansionNesting, emitted.Provenance.ExpansionChain.Count);
    }

    [Fact]
    public void BeyondMaxNestingReportsWorkOverflow()
    {
        var texts = new List<string>();
        for (var level = 0; level <= MacroLimits.MaxExpansionNesting; level++)
        {
            texts.Add(" REPT 1");
        }

        texts.Add(" NOP");
        for (var level = 0; level <= MacroLimits.MaxExpansionNesting; level++)
        {
            texts.Add(" ENDM");
        }

        var lines = ParseLines(texts.ToArray());

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("nesting", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void GeneratedLinesBudgetAbortsTheRun()
    {
        var texts = new List<string> { " REPT 256" };
        for (var index = 0; index < 300; index++)
        {
            texts.Add(" NOP");
        }

        texts.Add(" ENDM");
        texts.Add(" RET");
        var lines = ParseLines(texts.ToArray());

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Diagnostic.Code.Value);
        Assert.Contains("generated lines", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(MacroLimits.MaxExpandedLines, result.Lines.Count);
    }

    [Fact]
    public void IncludeChainsArePreservedThroughExpansion()
    {
        var lines = ParseLines("FOO: MACRO", " NOP", " ENDM", " FOO");
        var withInclude = new List<ExpandedLineNode>(lines);
        withInclude[3] = ExpandedLineNode.FromParts(
            lines[3].Line,
            lines[3].Provenance.WithInclude(IncludeFrame.FromParts(new SourceLocation("main", 1, 1), "main")));

        var result = CreateExpander().Expand(withInclude, new SymbolsNamer());

        Assert.Empty(result.Diagnostics);
        var emitted = Assert.Single(result.Lines);
        var include = Assert.Single(emitted.Provenance.IncludeChain);
        Assert.Equal("main", include.IncludedSourceName);
        Assert.Equal("FOO", Assert.Single(emitted.Provenance.ExpansionChain).Name);
    }

    [Fact]
    public void TableOverflowThroughExpanderKeepsTheTable()
    {
        var texts = new List<string>();
        for (var index = 0; index <= MacroLimits.MaxMacroDefinitions; index++)
        {
            texts.Add(string.Concat("M", index.ToString(), ": MACRO"));
            texts.Add(" NOP");
            texts.Add(" ENDM");
        }

        texts.Add(" M0");
        var lines = ParseLines(texts.ToArray());

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Diagnostic.Code.Value);
        Assert.StartsWith("ﾏｸﾛTBL overflow!", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("NOP", SingleStatement(Assert.Single(result.Lines)));
    }

    [Fact]
    public void OversizedBodyThroughExpanderIsRejected()
    {
        var texts = new List<string> { "FOO: MACRO" };
        for (var index = 0; index <= MacroLimits.MaxMacroBodyLines; index++)
        {
            texts.Add(" NOP");
        }

        texts.Add(" ENDM");
        texts.Add(" FOO");
        var lines = ParseLines(texts.ToArray());

        var result = CreateExpander().Expand(lines, new SymbolsNamer());

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-MAC-002", diagnostic.Diagnostic.Code.Value);
        Assert.StartsWith("ﾏｸﾛﾜｰｸ overflow!", diagnostic.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("FOO", SingleStatement(Assert.Single(result.Lines)));
    }

    private static IMacroExpander CreateExpander()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IMacroExpander>();
    }

    private static ILineParser CreateLineParser()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<ILineParser>();
    }

    private static List<ExpandedLineNode> ParseLines(params string[] texts)
    {
        var parser = CreateLineParser();
        var options = new LineParserOptions(allowMultiStatement: true);
        var lines = new List<ExpandedLineNode>(texts.Length);
        for (var index = 0; index < texts.Length; index++)
        {
            var parsed = parser.Parse(texts[index], "main", index + 1, options);
            Assert.Empty(parsed.Diagnostics);
            lines.Add(ExpandedLineNode.FromDirectLine(parsed.Line));
        }

        return lines;
    }

    private static string SingleStatement(ExpandedLineNode line) =>
        Assert.Single(line.Line.Statements).Text;

    private sealed class SymbolsNamer : IMacroLocalNamer
    {
        internal readonly List<RewriteCall> Calls = new();

        public string RewriteLocal(MacroDefinitionId definitionId, ExpansionId expansionId, string localName)
        {
            Calls.Add(new RewriteCall(definitionId, expansionId, localName));
            return MacroLocalSyntax.Rewrite(localName);
        }
    }

    private sealed record RewriteCall(MacroDefinitionId DefinitionId, ExpansionId ExpansionId, string LocalName);
}
