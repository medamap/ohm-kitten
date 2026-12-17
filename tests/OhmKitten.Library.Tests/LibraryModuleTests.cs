using OhmKitten.Library.Domain;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class LibraryModuleTests
{
    [Fact]
    public void ConstructorKeepsNameAndObject()
    {
        var source = LibraryFixtures.CreateObject(new[] { "START" });

        var module = new LibraryModule("video", source);

        Assert.Equal("video", module.ModuleName);
        Assert.Same(source, module.SourceObject);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ConstructorRejectsEmptyName(string name)
    {
        Assert.Throws<ArgumentException>(() => new LibraryModule(name, LibraryFixtures.CreateObject()));
    }

    [Fact]
    public void ConstructorRejectsNullName()
    {
        Assert.Throws<ArgumentException>(
            () => new LibraryModule(null!, LibraryFixtures.CreateObject()));
    }
}
