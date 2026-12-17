using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class SymbolReferenceResultTests
{
    [Fact]
    public void ResolvedCarriesValue()
    {
        var result = SymbolReferenceResult.Resolved(0x3000);

        Assert.True(result.IsResolved);
        Assert.Equal(0x3000u, result.Value);
    }

    [Fact]
    public void UnresolvedHasNoValue()
    {
        var result = SymbolReferenceResult.Unresolved();

        Assert.False(result.IsResolved);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void DefaultResultIsUnresolved()
    {
        var result = default(SymbolReferenceResult);

        Assert.False(result.IsResolved);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void EqualResultsAreEqual()
    {
        Assert.Equal(SymbolReferenceResult.Resolved(5), SymbolReferenceResult.Resolved(5));
        Assert.Equal(SymbolReferenceResult.Unresolved(), SymbolReferenceResult.Unresolved());
        Assert.True(SymbolReferenceResult.Resolved(5) == SymbolReferenceResult.Resolved(5));
        Assert.False(SymbolReferenceResult.Resolved(5) != SymbolReferenceResult.Resolved(5));
        Assert.Equal(
            SymbolReferenceResult.Resolved(5).GetHashCode(),
            SymbolReferenceResult.Resolved(5).GetHashCode());
    }

    [Fact]
    public void ResolvedZeroDiffersFromUnresolved()
    {
        Assert.NotEqual(SymbolReferenceResult.Resolved(0), SymbolReferenceResult.Unresolved());
    }

    [Fact]
    public void ResultsDifferingInValueAreNotEqual()
    {
        Assert.NotEqual(SymbolReferenceResult.Resolved(5), SymbolReferenceResult.Resolved(6));
    }

    [Fact]
    public void ResultDoesNotEqualOtherTypesOrNull()
    {
        var result = SymbolReferenceResult.Resolved(5);

        Assert.False(result.Equals(null));
        Assert.False(result.Equals(5));
    }
}
