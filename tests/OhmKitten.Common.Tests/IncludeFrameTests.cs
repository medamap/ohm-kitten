using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class IncludeFrameTests
{
    private static readonly SourceLocation IncludeSite = new("main", 5, 3);

    [Fact]
    public void PartsAreKept()
    {
        var frame = IncludeFrame.FromParts(IncludeSite, "lib");

        Assert.Equal(IncludeSite, frame.IncludeLocation);
        Assert.Equal("lib", frame.IncludedSourceName);
        Assert.True(frame.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentException>(() => IncludeFrame.FromParts(new SourceLocation(), "lib"));
        Assert.Throws<ArgumentException>(() => IncludeFrame.FromParts(IncludeSite, string.Empty));
    }
}
