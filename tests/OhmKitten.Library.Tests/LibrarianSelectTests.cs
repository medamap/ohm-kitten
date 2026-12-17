using OhmKitten.Library.Domain;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class LibrarianSelectTests
{
    [Fact]
    public void SelectPullsOnlyTheReferencedModule()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("wanted", LibraryFixtures.CreateObject(new[] { "START" })),
            LibraryFixtures.Module("unwanted", LibraryFixtures.CreateObject(new[] { "OTHER" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "START" });

        Assert.True(result.IsSuccess);
        Assert.Equal("wanted", result.Value.Single().ModuleName);
    }

    [Fact]
    public void SelectKeepsSeedOrder()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("first", LibraryFixtures.CreateObject(new[] { "AAA" })),
            LibraryFixtures.Module("second", LibraryFixtures.CreateObject(new[] { "ZZZ" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "ZZZ", "AAA" });

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new[] { "second", "first" },
            result.Value.Select(module => module.ModuleName).ToArray());
    }

    [Fact]
    public void SelectClosesTransitivelyOverModuleExternals()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("app", LibraryFixtures.CreateObject(
                new[] { "MAIN" }, new[] { "VIDEO", "AUDIO" })),
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject(
                new[] { "VIDEO" }, new[] { "TIMER" })),
            LibraryFixtures.Module("audio", LibraryFixtures.CreateObject(new[] { "AUDIO" })),
            LibraryFixtures.Module("timer", LibraryFixtures.CreateObject(new[] { "TIMER" })),
            LibraryFixtures.Module("unused", LibraryFixtures.CreateObject(new[] { "IDLE" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "MAIN" });

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new[] { "app", "video", "audio", "timer" },
            result.Value.Select(module => module.ModuleName).ToArray());
    }

    [Fact]
    public void SelectToleratesCycles()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("left", LibraryFixtures.CreateObject(
                new[] { "LEFT" }, new[] { "RIGHT" })),
            LibraryFixtures.Module("right", LibraryFixtures.CreateObject(
                new[] { "RIGHT" }, new[] { "LEFT" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "LEFT" });

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new[] { "left", "right" },
            result.Value.Select(module => module.ModuleName).ToArray());
    }

    [Fact]
    public void SelectToleratesSelfReference()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("solo", LibraryFixtures.CreateObject(
                new[] { "SOLO" }, new[] { "SOLO" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "SOLO" });

        Assert.True(result.IsSuccess);
        Assert.Equal("solo", result.Value.Single().ModuleName);
    }

    [Fact]
    public void SelectPullsEachModuleOnce()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("top", LibraryFixtures.CreateObject(
                new[] { "TOP" }, new[] { "SHARED" })),
            LibraryFixtures.Module("other", LibraryFixtures.CreateObject(
                new[] { "OTHER" }, new[] { "SHARED", "TOP" })),
            LibraryFixtures.Module("shared", LibraryFixtures.CreateObject(new[] { "SHARED" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "TOP", "OTHER" });

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new[] { "top", "other", "shared" },
            result.Value.Select(module => module.ModuleName).ToArray());
    }

    [Fact]
    public void SelectWithNoSeedsPullsNothing()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject(new[] { "START" })),
        }).Value;

        var result = librarian.Select(archive, Array.Empty<string>());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public void SelectIsCaseSensitive()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject(new[] { "START" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "start" });

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_UNRESOLVED_SYMBOL", result.Error.Code);
    }

    [Fact]
    public void SelectFailsOnUnknownSeed()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject(new[] { "START" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "MISSING" });

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_UNRESOLVED_SYMBOL", result.Error.Code);
        Assert.Contains("MISSING", result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SelectFailsOnUnknownTransitiveExternal()
    {
        var librarian = LibrarianCreateAddTests.CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("app", LibraryFixtures.CreateObject(
                new[] { "MAIN" }, new[] { "GHOST" })),
        }).Value;

        var result = librarian.Select(archive, new[] { "MAIN" });

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_UNRESOLVED_SYMBOL", result.Error.Code);
        Assert.Contains("GHOST", result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SelectRejectsNullArchive()
    {
        Assert.Throws<ArgumentNullException>(
            () => LibrarianCreateAddTests.CreateLibrarian().Select(null!, new[] { "START" }));
    }

    [Fact]
    public void SelectRejectsNullExternals()
    {
        var archive = LibrarianCreateAddTests.CreateLibrarian()
            .Create(Array.Empty<LibraryModule>()).Value;

        Assert.Throws<ArgumentNullException>(
            () => LibrarianCreateAddTests.CreateLibrarian().Select(archive, null!));
    }

    [Fact]
    public void SelectRejectsNullItems()
    {
        var archive = LibrarianCreateAddTests.CreateLibrarian()
            .Create(Array.Empty<LibraryModule>()).Value;

        Assert.Throws<ArgumentException>(
            () => LibrarianCreateAddTests.CreateLibrarian().Select(archive, new string[] { null! }));
    }
}
