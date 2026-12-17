using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ExpressionParserTests
{
    private static readonly IExpressionParser Parser = CreateParser();
    private static readonly IExpressionEvaluator Evaluator = CreateEvaluator();

    [Fact]
    public void Parse_preserves_original_literal_spelling_for_decimal_hex_and_binary()
    {
        var opts = new ExpressionParserOptions(multiplicativePrecedence: true, allowPercentLeadingSymbols: false);

        var dec = Parser.Parse("0", opts);
        Assert.True(dec.Success);
        Assert.Equal(ExpressionNodeKind.NumericLiteral, dec.Node!.Kind);
        Assert.Equal(0u, dec.Node.Literal!.Value.Value);
        Assert.Equal("0", dec.Node.Literal.Value.OriginalText);

        var hexSuffix = Parser.Parse("00H", opts);
        Assert.True(hexSuffix.Success);
        Assert.Equal(0u, hexSuffix.Node!.Literal!.Value.Value);
        Assert.Equal("00H", hexSuffix.Node.Literal.Value.OriginalText);

        var hexPrefix = Parser.Parse("$3000", opts);
        Assert.True(hexPrefix.Success);
        Assert.Equal(0x3000u, hexPrefix.Node!.Literal!.Value.Value);
        Assert.Equal("$3000", hexPrefix.Node.Literal.Value.OriginalText);

        var binPrefix = Parser.Parse("%1010", opts);
        Assert.True(binPrefix.Success);
        Assert.Equal(0b1010u, binPrefix.Node!.Literal!.Value.Value);
        Assert.Equal("%1010", binPrefix.Node.Literal.Value.OriginalText);
    }

    [Fact]
    public void Parse_respects_Y_switch_precedence_for_additive_and_multiplicative()
    {
        var withY = Parser.Parse("1 + 2 * 3", new ExpressionParserOptions(true, false));
        var withoutY = Parser.Parse("1 + 2 * 3", new ExpressionParserOptions(false, false));

        Assert.True(withY.Success);
        Assert.True(withoutY.Success);

        var ctx = new ExpressionEvaluationContext(0, new EmptySymbolResolver());
        Assert.Equal(7u, Evaluator.Evaluate(withY.Node!, ctx).Value);
        Assert.Equal(9u, Evaluator.Evaluate(withoutY.Node!, ctx).Value);
    }

    [Fact]
    public void Parse_handles_percent_switch_and_current_location_and_escaped_symbols()
    {
        var pctSym = Parser.Parse("%FLAG + $ + $$GLOBAL", new ExpressionParserOptions(true, true));
        Assert.True(pctSym.Success);

        var ctx = new ExpressionEvaluationContext(
            0x3000,
            new MapSymbolResolver(new Dictionary<string, uint>(StringComparer.Ordinal)
            {
                ["%FLAG"] = 4,
                ["$$GLOBAL"] = 0x10
            }));
        Assert.Equal(0x3014u, Evaluator.Evaluate(pctSym.Node!, ctx).Value);
    }

    [Fact]
    public void Parse_handles_parentheses_unary_and_char_literal()
    {
        var parsed = Parser.Parse("(('A' + 1) << 1) - (-2)", new ExpressionParserOptions(true, false));
        Assert.True(parsed.Success);

        var ctx = new ExpressionEvaluationContext(0, new EmptySymbolResolver());
        // (('A'=65 + 1) << 1) - (-2) = 132 + 2 = 134
        Assert.Equal(134u, Evaluator.Evaluate(parsed.Node!, ctx).Value);
    }

    [Fact]
    public void Parse_reports_diagnostics_for_empty_and_unclosed_parenthesis()
    {
        var opts = new ExpressionParserOptions(true, false);

        var empty = Parser.Parse("   ", opts);
        Assert.False(empty.Success);
        Assert.Equal("OHM-SYN-004", empty.Diagnostics[0].Code.Value);

        var unclosed = Parser.Parse("(1 + 2", opts);
        Assert.False(unclosed.Success);
        Assert.Equal("OHM-SYN-005", unclosed.Diagnostics[0].Code.Value);
    }

    [Theory]
    [InlineData("#KBFAD", 0x1F76u)]
    [InlineData("#POKE@", 0x1F97u)]
    [InlineData("!XC", 0xC100u)]
    [InlineData("!SPSAVE+1", 0xC201u)]
    [InlineData("[HL]+2", 0x1F83u)]
    public void BracketHashBangAtSymbolsParseAndEvaluateInExpressions(string expr, uint expected)
    {
        var parsed = CreateParser().Parse(expr, new ExpressionParserOptions());

        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        var resolver = new MapSymbolResolver(new Dictionary<string, uint>
        {
            ["#KBFAD"] = 0x1F76u,
            ["#POKE@"] = 0x1F97u,
            ["!XC"] = 0xC100u,
            ["!SPSAVE"] = 0xC200u,
            ["[HL]"] = 0x1F81u,
        });
        var eval = CreateEvaluator().Evaluate(parsed.Node!, new ExpressionEvaluationContext(0u, resolver));
        Assert.True(eval.IsResolved);
        Assert.Equal(expected, eval.Value);
    }

    [Theory]
    [InlineData("\"7\"", 0x37u)]
    [InlineData("'7'", 0x37u)]
    [InlineData("\"-\"", 0x2Du)]
    [InlineData("'A'", 0x41u)]
    [InlineData("\" \"", 0x20u)]
    public void Single_character_literal_evaluates_to_ascii_code_and_preserves_spelling(string expr, uint expected)
    {
        var parsed = Parser.Parse(expr, new ExpressionParserOptions(true, false));
        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(ExpressionNodeKind.NumericLiteral, parsed.Node!.Kind);
        Assert.Equal(expected, parsed.Node.Literal!.Value.Value);
        Assert.Equal(expr, parsed.Node.Literal.Value.OriginalText);

        var eval = Evaluator.Evaluate(parsed.Node, new ExpressionEvaluationContext(0u, new EmptySymbolResolver()));
        Assert.True(eval.IsResolved);
        Assert.Equal(expected, eval.Value);
    }

    [Theory]
    [InlineData("\"AB\"")]
    [InlineData("'AB'")]
    [InlineData("\"123\"")]
    [InlineData("\"\"")]
    [InlineData("''")]
    [InlineData("\"\"\"")]
    [InlineData("\"A")]
    public void Multi_character_and_empty_character_literals_are_rejected_without_fixing_semantics(string expr)
    {
        var parsed = Parser.Parse(expr, new ExpressionParserOptions(true, false));
        Assert.False(parsed.Success);
        Assert.Equal("OHM-SYN-004", parsed.Diagnostics[0].Code.Value);
    }

    [Theory]
    [InlineData("-128", 0xFFFFFF80u, true)]
    [InlineData("-128", 0xFFFFFF80u, false)]
    [InlineData("-MSP", 0xFFFFFFF6u, true)]
    [InlineData("-MSP", 0xFFFFFFF6u, false)]
    [InlineData("+MSP/2", 5u, true)]
    [InlineData("+MSP/2", 5u, false)]
    [InlineData("080H", 0x80u, true)]
    [InlineData("080H", 0x80u, false)]
    public void Unary_signs_and_hex_suffix_parse_and_evaluate_under_both_Y_systems(string expr, uint expected, bool yOn)
    {
        var parsed = Parser.Parse(expr, new ExpressionParserOptions(yOn, false));
        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));

        var resolver = new MapSymbolResolver(new Dictionary<string, uint> { ["MSP"] = 10u });
        var eval = Evaluator.Evaluate(parsed.Node!, new ExpressionEvaluationContext(0u, resolver));
        Assert.True(eval.IsResolved);
        Assert.Equal(expected, eval.Value);
    }

    [Theory]
    [InlineData("$NO")]
    [InlineData("$no")]
    public void DollarNo_parses_as_LineNumber_and_evaluates_from_context(string expr)
    {
        var parsed = Parser.Parse(expr, new ExpressionParserOptions(true, false));
        Assert.True(parsed.Success, string.Join("; ", parsed.Diagnostics.Select(d => d.Message)));
        Assert.Equal(ExpressionNodeKind.LineNumber, parsed.Node!.Kind);

        var resolved = Evaluator.Evaluate(parsed.Node, new ExpressionEvaluationContext(0u, new EmptySymbolResolver(), lineNumber: 42u));
        Assert.True(resolved.IsResolved);
        Assert.Equal(42u, resolved.Value);

        var unresolved = Evaluator.Evaluate(parsed.Node, new ExpressionEvaluationContext(0u, new EmptySymbolResolver()));
        Assert.True(unresolved.IsUnresolved);
    }

    [Fact]
    public void DollarNo_followed_by_identifier_chars_is_not_parsed_as_LineNumber()
    {
        var parsed = Parser.Parse("$NODE", new ExpressionParserOptions(true, false));
        Assert.False(parsed.Success);
    }

    [Fact]
    public void Numeric_parsing_is_invariant_culture_independent()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
            var parsed = Parser.Parse("080H + 8191*2 - (-128)", new ExpressionParserOptions(true, false));
            Assert.True(parsed.Success);
            var eval = Evaluator.Evaluate(parsed.Node!, new ExpressionEvaluationContext(0u, new EmptySymbolResolver()));
            Assert.True(eval.IsResolved);
            Assert.Equal(0x80u + 16382u + 128u, eval.Value);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    private static IExpressionParser CreateParser()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IExpressionParser>();
    }

    private static IExpressionEvaluator CreateEvaluator()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<IExpressionEvaluator>();
    }

    private sealed class EmptySymbolResolver : ISymbolResolver
    {
        public ExpressionValue ResolveSymbol(string name) => ExpressionValue.Unresolved();
    }

    private sealed class MapSymbolResolver(Dictionary<string, uint> map) : ISymbolResolver
    {
        public ExpressionValue ResolveSymbol(string name) =>
            map.TryGetValue(name, out var value)
                ? ExpressionValue.Resolved(value)
                : ExpressionValue.Unresolved();
    }
}
