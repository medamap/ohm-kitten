using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Library.Domain;
using OhmKitten.Library.Infrastructure;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class LibrarianCreateAddTests
{
    [Fact]
    public void CreateBuildsArchiveInModelOrder()
    {
        var librarian = CreateLibrarian();
        var modules = new[]
        {
            LibraryFixtures.Module("zebra", LibraryFixtures.CreateObject(new[] { "Z" })),
            LibraryFixtures.Module("apple", LibraryFixtures.CreateObject(new[] { "A" })),
        };

        var result = librarian.Create(modules);

        Assert.True(result.IsSuccess);
        LibraryAssertions.AssertEqualModules(modules, result.Value.Modules);
    }

    [Fact]
    public void CreateAcceptsEmptyInput()
    {
        var result = CreateLibrarian().Create(Array.Empty<LibraryModule>());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Modules);
    }

    [Fact]
    public void CreateRejectsDuplicateModuleNames()
    {
        var librarian = CreateLibrarian();

        var result = librarian.Create(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject()),
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject()),
        });

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_DUPLICATE_MODULE", result.Error.Code);
    }

    [Fact]
    public void CreateRejectsDuplicatePublics()
    {
        var librarian = CreateLibrarian();

        var result = librarian.Create(new[]
        {
            LibraryFixtures.Module("one", LibraryFixtures.CreateObject(new[] { "SHARED" })),
            LibraryFixtures.Module("two", LibraryFixtures.CreateObject(new[] { "SHARED" })),
        });

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_DUPLICATE_PUBLIC", result.Error.Code);
    }

    [Fact]
    public void CreateRejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>(() => CreateLibrarian().Create(null!));
    }

    [Fact]
    public void CreateRejectsNullItems()
    {
        Assert.Throws<ArgumentException>(() => CreateLibrarian().Create(new LibraryModule[] { null! }));
    }

    [Fact]
    public void AddAppendsModule()
    {
        var librarian = CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("one", LibraryFixtures.CreateObject(new[] { "AAA" })),
        }).Value;

        var result = librarian.Add(
            archive, LibraryFixtures.Module("two", LibraryFixtures.CreateObject(new[] { "ZZZ" })));

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new[] { "one", "two" },
            result.Value.Modules.Select(module => module.ModuleName).ToArray());
        Assert.Equal("one", result.Value.Index["AAA"]);
        Assert.Equal("two", result.Value.Index["ZZZ"]);
    }

    [Fact]
    public void AddKeepsOriginalArchiveUnchanged()
    {
        var librarian = CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("one", LibraryFixtures.CreateObject(new[] { "AAA" })),
        }).Value;

        var result = librarian.Add(
            archive, LibraryFixtures.Module("two", LibraryFixtures.CreateObject(new[] { "ZZZ" })));

        Assert.True(result.IsSuccess);
        Assert.Single(archive.Modules);
        Assert.Single(archive.Index);
    }

    [Fact]
    public void AddRejectsDuplicateModuleName()
    {
        var librarian = CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject(new[] { "AAA" })),
        }).Value;

        var result = librarian.Add(
            archive, LibraryFixtures.Module("video", LibraryFixtures.CreateObject(new[] { "ZZZ" })));

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_DUPLICATE_MODULE", result.Error.Code);
    }

    [Fact]
    public void AddRejectsDuplicatePublic()
    {
        var librarian = CreateLibrarian();
        var archive = librarian.Create(new[]
        {
            LibraryFixtures.Module("one", LibraryFixtures.CreateObject(new[] { "SHARED" })),
        }).Value;

        var result = librarian.Add(
            archive, LibraryFixtures.Module("two", LibraryFixtures.CreateObject(new[] { "SHARED" })));

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_DUPLICATE_PUBLIC", result.Error.Code);
    }

    [Fact]
    public void AddRejectsNullArchive()
    {
        Assert.Throws<ArgumentNullException>(() => CreateLibrarian().Add(
            null!, LibraryFixtures.Module("two", LibraryFixtures.CreateObject())));
    }

    [Fact]
    public void AddRejectsNullModule()
    {
        var archive = CreateLibrarian().Create(Array.Empty<LibraryModule>()).Value;

        Assert.Throws<ArgumentNullException>(() => CreateLibrarian().Add(archive, null!));
    }

    internal static ILibrarian CreateLibrarian()
    {
        var services = new ServiceCollection().AddLibrary();
        services.AddSingleton<ISourceObjectCodec, FakeSourceObjectCodec>();
        return services.BuildServiceProvider().GetRequiredService<ILibrarian>();
    }
}
