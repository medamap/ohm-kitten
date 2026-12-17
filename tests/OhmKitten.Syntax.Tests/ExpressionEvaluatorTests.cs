using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ExpressionEvaluatorTests
{
    private const string IllegalExpressionCode = "OHM-SYN-004";

    [Fact]
    public void AddSyntaxRegistersOneResolvableEvaluator()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IExpressionEvaluator));

        using var provider = services.BuildServiceProvider();
        var evaluator = provider.GetRequiredService<IExpressionEvaluator>();
        var value = evaluator.Evaluate(
            ExpressionNode.ForNumericLiteral(new NumericLiteral(1, "1")),
            new ExpressionEvaluationContext(0, new StubSymbolResolver()));

        Assert.True(value.IsResolved);
        Assert.Equal(1u, value.Value);
    }

    [Theory]
    [InlineData(0u, "0")]
    [InlineData(0u, "00H")]
    [InlineData(0u, "$00")]
    [InlineData(65535u, "0FFFFH")]
    public void Numeric_literal_evaluates_to_its_value(uint value, string originalText)
    {
        var node = ExpressionNode.ForNumericLiteral(new NumericLiteral(value, originalText));
        var result = CreateEvaluator().Evaluate(node, CreateContext());

        Assert.True(result.IsResolved);
        Assert.Equal(value, result.Value);
        Assert.Equal(originalText, node.Literal!.Value.OriginalText);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(0x3000u)]
    [InlineData(65535u)]
    public void Current_location_evaluates_to_the_context_location_counter(uint locationCounter)
    {
        var context = new ExpressionEvaluationContext(locationCounter, new StubSymbolResolver());
        var result = CreateEvaluator().Evaluate(ExpressionNode.CurrentLocation, context);

        Assert.True(result.IsResolved);
        Assert.Equal(locationCounter, result.Value);
    }

    [Fact]
    public void Symbol_reference_resolves_through_the_port()
    {
        var resolver = new StubSymbolResolver(
            new Dictionary<string, ExpressionValue>
            {
                ["LABEL"] = ExpressionValue.Resolved(0x3000),
                ["BROKEN"] = ExpressionValue.Failure(new Error(IllegalExpressionCode, "Illegal expression"))
            });
        var evaluator = CreateEvaluator();

        var resolved = evaluator.Evaluate(
            ExpressionNode.ForSymbolReference("LABEL"),
            CreateContext(resolver));
        Assert.True(resolved.IsResolved);
        Assert.Equal(0x3000u, resolved.Value);

        var unresolved = evaluator.Evaluate(
            ExpressionNode.ForSymbolReference("FORWARD"),
            CreateContext(resolver));
        Assert.True(unresolved.IsUnresolved);

        var failure = evaluator.Evaluate(
            ExpressionNode.ForSymbolReference("BROKEN"),
            CreateContext(resolver));
        Assert.True(failure.IsError);
    }

    [Fact]
    public void Symbol_names_reach_the_port_verbatim()
    {
        var resolver = new StubSymbolResolver();
        var result = CreateEvaluator().Evaluate(
            ExpressionNode.ForSymbolReference("MiXeD_Label1"),
            CreateContext(resolver));

        Assert.True(result.IsUnresolved);
        Assert.Equal(new[] { "MiXeD_Label1" }, resolver.SeenNames);
    }

    [Theory]
    [InlineData("$NO")]
    [InlineData("$")]
    public void Dollar_prefixed_names_resolve_through_the_port_like_any_symbol(string name)
    {
        var resolver = new StubSymbolResolver(
            new Dictionary<string, ExpressionValue> { [name] = ExpressionValue.Resolved(7) });

        var resolved = CreateEvaluator().Evaluate(
            ExpressionNode.ForSymbolReference(name),
            CreateContext(resolver));
        Assert.True(resolved.IsResolved);
        Assert.Equal(7u, resolved.Value);

        var unresolved = CreateEvaluator().Evaluate(
            ExpressionNode.ForSymbolReference(name),
            CreateContext(new StubSymbolResolver()));
        Assert.True(unresolved.IsUnresolved);
    }

    [Fact]
    public void Register_reference_is_an_error_without_a_numeric_value()
    {
        var result = CreateEvaluator().Evaluate(
            ExpressionNode.ForRegisterReference("IXH"),
            CreateContext());

        Assert.True(result.IsError);
        Assert.Equal(IllegalExpressionCode, result.Error.Code);
        Assert.Contains("IXH", result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Line_number_node_evaluates_to_context_line_number_or_unresolved()
    {
        var evaluator = CreateEvaluator();

        var resolved = evaluator.Evaluate(
            ExpressionNode.LineNumber,
            new ExpressionEvaluationContext(0u, new StubSymbolResolver(), lineNumber: 123u));
        Assert.True(resolved.IsResolved);
        Assert.Equal(123u, resolved.Value);

        var unresolved = evaluator.Evaluate(ExpressionNode.LineNumber, CreateContext());
        Assert.True(unresolved.IsUnresolved);
    }

    [Fact]
    public void Memory_reference_and_bit_test_nodes_report_illegal_expression_when_evaluated_numerically()
    {
        var evaluator = CreateEvaluator();

        var mem = evaluator.Evaluate(
            ExpressionNode.ForMemoryReference(ExpressionNode.ForSymbolReference("DE")),
            CreateContext());
        Assert.True(mem.IsError);
        Assert.Equal(IllegalExpressionCode, mem.Error.Code);

        var bit = evaluator.Evaluate(
            ExpressionNode.ForBitTest(
                ExpressionNode.ForNumericLiteral(new NumericLiteral(2u, "2")),
                ExpressionNode.ForSymbolReference("B")),
            CreateContext());
        Assert.True(bit.IsError);
        Assert.Equal(IllegalExpressionCode, bit.Error.Code);
    }

    [Theory]
    [InlineData("+", 5u, 5u)]
    [InlineData("-", 5u, 4294967291u)]
    [InlineData("-", 0u, 0u)]
    [InlineData("~", 5u, 4294967290u)]
    [InlineData("~", 0u, 4294967295u)]
    public void Unary_operators_evaluate(string token, uint operand, uint expected)
    {
        var node = ExpressionNode.ForUnaryOperation(
            token,
            ExpressionNode.ForNumericLiteral(new NumericLiteral(operand, operand.ToString(CultureInfo.InvariantCulture))));
        var result = CreateEvaluator().Evaluate(node, CreateContext());

        Assert.True(result.IsResolved);
        Assert.Equal(expected, result.Value);
    }

    public static IEnumerable<object[]> BinaryCases =>
    [
        ["+", 1u, 2u, 3u],
        ["-", 5u, 8u, 4294967293u],
        ["*", 0x10000u, 0x10000u, 0u],
        ["/", 7u, 2u, 3u],
        ["=", 4u, 4u, 1u],
        ["=", 4u, 5u, 0u],
        ["<>", 4u, 5u, 1u],
        ["<>", 4u, 4u, 0u],
        ["<", 4u, 5u, 1u],
        ["<", 4294967295u, 1u, 0u],
        [">", 5u, 4u, 1u],
        ["<=", 4u, 4u, 1u],
        [">=", 3u, 4u, 0u],
        ["&", 0x0Fu, 0x38u, 0x08u],
        ["|", 0x0Fu, 0x38u, 0x3Fu],
        ["^", 0x0Fu, 0x38u, 0x37u],
        ["<<", 1u, 4u, 16u],
        ["<<", 1u, 31u, 2147483648u],
        ["<<", 1u, 32u, 0u],
        [">>", 2147483648u, 31u, 1u],
        [">>", 2147483648u, 32u, 0u]
    ];

    [Theory]
    [MemberData(nameof(BinaryCases))]
    public void Binary_operators_evaluate(string token, uint left, uint right, uint expected)
    {
        var node = ExpressionNode.ForBinaryOperation(
            token,
            ExpressionNode.ForNumericLiteral(new NumericLiteral(left, left.ToString(CultureInfo.InvariantCulture))),
            ExpressionNode.ForNumericLiteral(new NumericLiteral(right, right.ToString(CultureInfo.InvariantCulture))));
        var result = CreateEvaluator().Evaluate(node, CreateContext());

        Assert.True(result.IsResolved);
        Assert.Equal(expected, result.Value);
    }

    [Fact]
    public void Division_by_zero_is_an_error()
    {
        var node = ExpressionNode.ForBinaryOperation(
            "/",
            ExpressionNode.ForNumericLiteral(new NumericLiteral(1, "1")),
            ExpressionNode.ForNumericLiteral(new NumericLiteral(0, "0")));
        var result = CreateEvaluator().Evaluate(node, CreateContext());

        Assert.True(result.IsError);
        Assert.Equal(IllegalExpressionCode, result.Error.Code);
        Assert.Contains("division by zero", result.Error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("^^")]
    [InlineData("AND")]
    [InlineData("<<")]
    public void Unknown_unary_operators_are_errors_without_evaluating_the_operand(string token)
    {
        var resolver = new StubSymbolResolver();
        var node = ExpressionNode.ForUnaryOperation(token, ExpressionNode.ForSymbolReference("LABEL"));
        var result = CreateEvaluator().Evaluate(node, CreateContext(resolver));

        Assert.True(result.IsError);
        Assert.Equal(IllegalExpressionCode, result.Error.Code);
        Assert.Contains("unary", result.Error.Message, StringComparison.Ordinal);
        Assert.Contains(token, result.Error.Message, StringComparison.Ordinal);
        Assert.Empty(resolver.SeenNames);
    }

    [Theory]
    [InlineData("^^")]
    [InlineData("~")]
    [InlineData("MOD")]
    public void Unknown_binary_operators_are_errors_without_evaluating_either_side(string token)
    {
        var resolver = new StubSymbolResolver();
        var node = ExpressionNode.ForBinaryOperation(
            token,
            ExpressionNode.ForSymbolReference("LEFT"),
            ExpressionNode.ForSymbolReference("RIGHT"));
        var result = CreateEvaluator().Evaluate(node, CreateContext(resolver));

        Assert.True(result.IsError);
        Assert.Equal(IllegalExpressionCode, result.Error.Code);
        Assert.Contains("binary", result.Error.Message, StringComparison.Ordinal);
        Assert.Contains(token, result.Error.Message, StringComparison.Ordinal);
        Assert.Empty(resolver.SeenNames);
    }

    [Fact]
    public void Unresolved_operands_propagate_unresolved()
    {
        var evaluator = CreateEvaluator();
        var context = CreateContext();

        var unary = evaluator.Evaluate(
            ExpressionNode.ForUnaryOperation("-", ExpressionNode.ForSymbolReference("FORWARD")),
            context);
        Assert.True(unary.IsUnresolved);

        var leftOpen = evaluator.Evaluate(
            ExpressionNode.ForBinaryOperation(
                "+",
                ExpressionNode.ForSymbolReference("FORWARD"),
                ExpressionNode.ForNumericLiteral(new NumericLiteral(1, "1"))),
            context);
        Assert.True(leftOpen.IsUnresolved);

        var rightOpen = evaluator.Evaluate(
            ExpressionNode.ForBinaryOperation(
                "+",
                ExpressionNode.ForNumericLiteral(new NumericLiteral(1, "1")),
                ExpressionNode.ForSymbolReference("FORWARD")),
            context);
        Assert.True(rightOpen.IsUnresolved);
    }

    [Fact]
    public void Errors_propagate_with_the_left_error_winning()
    {
        var leftError = new Error(IllegalExpressionCode, "Illegal expression: left.");
        var rightError = new Error(IllegalExpressionCode, "Illegal expression: right.");
        var resolver = new StubSymbolResolver(
            new Dictionary<string, ExpressionValue>
            {
                ["LEFT"] = ExpressionValue.Failure(leftError),
                ["RIGHT"] = ExpressionValue.Failure(rightError)
            });
        var evaluator = CreateEvaluator();

        var unary = evaluator.Evaluate(
            ExpressionNode.ForUnaryOperation("-", ExpressionNode.ForSymbolReference("LEFT")),
            CreateContext(resolver));
        Assert.True(unary.IsError);
        Assert.Equal(leftError, unary.Error);

        var both = evaluator.Evaluate(
            ExpressionNode.ForBinaryOperation(
                "+",
                ExpressionNode.ForSymbolReference("LEFT"),
                ExpressionNode.ForSymbolReference("RIGHT")),
            CreateContext(resolver));
        Assert.True(both.IsError);
        Assert.Equal(leftError, both.Error);
    }

    [Fact]
    public void Errors_win_over_unresolved_operands()
    {
        var failure = new Error(IllegalExpressionCode, "Illegal expression: broken.");
        var resolver = new StubSymbolResolver(
            new Dictionary<string, ExpressionValue> { ["BROKEN"] = ExpressionValue.Failure(failure) });
        var evaluator = CreateEvaluator();

        var leftBroken = evaluator.Evaluate(
            ExpressionNode.ForBinaryOperation(
                "+",
                ExpressionNode.ForSymbolReference("BROKEN"),
                ExpressionNode.ForSymbolReference("FORWARD")),
            CreateContext(resolver));
        Assert.True(leftBroken.IsError);

        var rightBroken = evaluator.Evaluate(
            ExpressionNode.ForBinaryOperation(
                "+",
                ExpressionNode.ForSymbolReference("FORWARD"),
                ExpressionNode.ForSymbolReference("BROKEN")),
            CreateContext(resolver));
        Assert.True(rightBroken.IsError);
        Assert.Equal(failure, rightBroken.Error);
    }

    [Fact]
    public void Division_by_an_unresolved_value_stays_unresolved()
    {
        var node = ExpressionNode.ForBinaryOperation(
            "/",
            ExpressionNode.ForNumericLiteral(new NumericLiteral(1, "1")),
            ExpressionNode.ForSymbolReference("FORWARD"));
        var result = CreateEvaluator().Evaluate(node, CreateContext());

        Assert.True(result.IsUnresolved);
    }

    [Fact]
    public void Every_table_operator_evaluates_sample_operands()
    {
        var evaluator = CreateEvaluator();
        var context = CreateContext();

        foreach (var entry in ExpressionOperators.All)
        {
            var node = entry.Arity == ExpressionOperatorArity.Unary
                ? ExpressionNode.ForUnaryOperation(
                    entry.Token,
                    ExpressionNode.ForNumericLiteral(new NumericLiteral(4, "4")))
                : ExpressionNode.ForBinaryOperation(
                    entry.Token,
                    ExpressionNode.ForNumericLiteral(new NumericLiteral(4, "4")),
                    ExpressionNode.ForNumericLiteral(new NumericLiteral(2, "2")));
            var result = evaluator.Evaluate(node, context);

            Assert.True(
                result.IsResolved,
                $"Operator '{entry.Token}' ({entry.Arity}) should evaluate sample operands.");
        }
    }

    [Fact]
    public void Evaluate_rejects_a_null_node_and_an_invalid_context()
    {
        var evaluator = CreateEvaluator();

        Assert.Throws<ArgumentNullException>(() => evaluator.Evaluate(null!, CreateContext()));
        Assert.Throws<ArgumentException>(() => evaluator.Evaluate(
            ExpressionNode.CurrentLocation,
            default));
    }

    private static IExpressionEvaluator CreateEvaluator()
    {
        var provider = new ServiceCollection()
            .AddSyntax()
            .BuildServiceProvider();
        return provider.GetRequiredService<IExpressionEvaluator>();
    }

    private static ExpressionEvaluationContext CreateContext() =>
        new(0, new StubSymbolResolver());

    private static ExpressionEvaluationContext CreateContext(ISymbolResolver resolver) =>
        new(0, resolver);

    private sealed class StubSymbolResolver : ISymbolResolver
    {
        private readonly Dictionary<string, ExpressionValue> _values;
        private readonly List<string> _seenNames = [];

        public StubSymbolResolver()
            : this(new Dictionary<string, ExpressionValue>())
        {
        }

        public StubSymbolResolver(Dictionary<string, ExpressionValue> values)
        {
            _values = new Dictionary<string, ExpressionValue>(values, StringComparer.Ordinal);
        }

        public IReadOnlyList<string> SeenNames => _seenNames;

        public ExpressionValue ResolveSymbol(string name)
        {
            _seenNames.Add(name);

            if (_values.TryGetValue(name, out var value))
            {
                return value;
            }

            return ExpressionValue.Unresolved();
        }
    }
}
