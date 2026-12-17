using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class SymbolNameFixupEvaluatorTests
{
    [Fact]
    public void ExactNameResolves()
    {
        var evaluator = new SymbolNameFixupEvaluator();
        var symbols = new Dictionary<string, long> { ["START"] = 0x1234 };

        Assert.True(evaluator.TryEvaluate("START", symbols, out var value));
        Assert.Equal(0x1234, value);
    }

    [Fact]
    public void MatchingIsCaseSensitive()
    {
        var evaluator = new SymbolNameFixupEvaluator();
        var symbols = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase) { ["START"] = 1 };

        Assert.False(evaluator.TryEvaluate("start", symbols, out _));
    }

    [Fact]
    public void UnknownNameFails()
    {
        var evaluator = new SymbolNameFixupEvaluator();
        var symbols = new Dictionary<string, long> { ["START"] = 1 };

        Assert.False(evaluator.TryEvaluate("MISSING", symbols, out var value));
        Assert.Equal(0, value);
    }

    [Fact]
    public void CompoundExpressionFails()
    {
        var evaluator = new SymbolNameFixupEvaluator();
        var symbols = new Dictionary<string, long> { ["START"] = 1 };

        Assert.False(evaluator.TryEvaluate("START+1", symbols, out _));
    }

    [Fact]
    public void BlankExpressionFails()
    {
        var evaluator = new SymbolNameFixupEvaluator();

        Assert.False(evaluator.TryEvaluate(" ", new Dictionary<string, long>(), out _));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        var evaluator = new SymbolNameFixupEvaluator();

        Assert.Throws<ArgumentNullException>(() => evaluator.TryEvaluate(null!, new Dictionary<string, long>(), out _));
        Assert.Throws<ArgumentNullException>(() => evaluator.TryEvaluate("START", null!, out _));
    }
}
