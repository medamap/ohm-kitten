using OhmKitten.Library.Domain;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class LibraryArchiveTests
{
    [Fact]
    public void EmptyArchiveHasNoModulesOrIndex()
    {
        var archive = new LibraryArchive(Array.Empty<LibraryModule>());

        Assert.Empty(archive.Modules);
        Assert.Empty(archive.Index);
        Assert.False(archive.TryFindModule("ANY", out _));
    }

    [Fact]
    public void ConstructorKeepsModelOrder()
    {
        var archive = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("zebra", LibraryFixtures.CreateObject(new[] { "Z" })),
            LibraryFixtures.Module("apple", LibraryFixtures.CreateObject(new[] { "A" })),
        });

        Assert.Equal(
            new[] { "zebra", "apple" },
            archive.Modules.Select(module => module.ModuleName).ToArray());
    }

    [Fact]
    public void IndexMapsEveryPublicToItsModuleInOrdinalOrder()
    {
        var archive = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("second", LibraryFixtures.CreateObject(new[] { "ZEBRA", "apple" })),
            LibraryFixtures.Module("first", LibraryFixtures.CreateObject(new[] { "MANGO" })),
        });

        Assert.Equal(
            new[] { "MANGO", "ZEBRA", "apple" },
            archive.Index.Keys.ToArray());
        Assert.Equal("first", archive.Index["MANGO"]);
        Assert.Equal("second", archive.Index["ZEBRA"]);
        Assert.Equal("second", archive.Index["apple"]);
    }

    [Fact]
    public void TryFindModuleIsCaseSensitive()
    {
        var module = LibraryFixtures.Module("video", LibraryFixtures.CreateObject(new[] { "START" }));
        var archive = new LibraryArchive(new[] { module });

        Assert.True(archive.TryFindModule("START", out var found));
        Assert.Same(module, found);
        Assert.False(archive.TryFindModule("start", out var missing));
        Assert.Null(missing);
    }

    [Fact]
    public void ConstructorRejectsDuplicateModuleNames()
    {
        var exception = Assert.Throws<ArgumentException>(() => new LibraryArchive(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject()),
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject()),
        }));

        Assert.Contains("video", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConstructorRejectsDuplicatePublicsAcrossModules()
    {
        var exception = Assert.Throws<ArgumentException>(() => new LibraryArchive(new[]
        {
            LibraryFixtures.Module("one", LibraryFixtures.CreateObject(new[] { "SHARED" })),
            LibraryFixtures.Module("two", LibraryFixtures.CreateObject(new[] { "SHARED" })),
        }));

        Assert.Contains("SHARED", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConstructorRejectsNullModules()
    {
        Assert.Throws<ArgumentNullException>(() => new LibraryArchive(null!));
    }

    [Fact]
    public void ConstructorRejectsNullItems()
    {
        Assert.Throws<ArgumentException>(() => new LibraryArchive(new LibraryModule[] { null! }));
    }

    [Fact]
    public void TryFindModuleRejectsNullName()
    {
        var archive = new LibraryArchive(Array.Empty<LibraryModule>());

        Assert.Throws<ArgumentNullException>(() => archive.TryFindModule(null!, out _));
    }
}
