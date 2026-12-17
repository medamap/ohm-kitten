using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ConditionalFilterContextTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void PassOneAndTwoAreAccepted(int pass)
    {
        var context = new ConditionalFilterContext(pass, 0x3000, new StubResolver());

        Assert.Equal(pass, context.Pass);
        Assert.Equal(0x3000u, context.LocationCounter);
        Assert.NotNull(context.SymbolResolver);
        Assert.True(context.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    public void OtherPassesAreRejected(int pass)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConditionalFilterContext(pass, 0, new StubResolver()));
    }

    [Fact]
    public void NullResolverIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ConditionalFilterContext(1, 0, null!));
    }

    [Fact]
    public void DefaultValueIsInvalid()
    {
        Assert.False(default(ConditionalFilterContext).IsValid);
    }

    [Fact]
    public void ContextsSharingOneResolverAreEqual()
    {
        var resolver = new StubResolver();

        Assert.Equal(new ConditionalFilterContext(1, 7, resolver), new ConditionalFilterContext(1, 7, resolver));
        Assert.NotEqual(new ConditionalFilterContext(1, 7, resolver), new ConditionalFilterContext(2, 7, resolver));
        Assert.NotEqual(new ConditionalFilterContext(1, 7, resolver), new ConditionalFilterContext(1, 8, resolver));
        Assert.NotEqual(new ConditionalFilterContext(1, 7, resolver), new ConditionalFilterContext(1, 7, new StubResolver()));
    }

    private sealed class StubResolver : ISymbolResolver
    {
        public ExpressionValue ResolveSymbol(string name) => ExpressionValue.Unresolved();
    }
}
