using OhmKitten.Library.Domain;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class NativeLibraryDeterminismTests
{
    [Fact]
    public void SameInputAlwaysYieldsIdenticalBytes()
    {
        var format = NativeLibraryRoundTripTests.CreateFormat();
        var archive = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateRichObject()),
            LibraryFixtures.Module("audio", LibraryFixtures.CreateObject(
                new[] { "PLAY", "STOP" }, new[] { "TIMER" })),
        });

        var first = format.Write(archive);
        for (var iteration = 0; iteration < 100; iteration++)
        {
            Assert.Equal(first, format.Write(archive));
        }
    }

    [Fact]
    public void ModuleInputOrderDoesNotChangeBytes()
    {
        var format = NativeLibraryRoundTripTests.CreateFormat();
        var forward = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("apple", LibraryFixtures.CreateObject(new[] { "A" })),
            LibraryFixtures.Module("mango", LibraryFixtures.CreateObject(new[] { "M" })),
            LibraryFixtures.Module("zebra", LibraryFixtures.CreateObject(new[] { "Z" })),
        });
        var reverse = new LibraryArchive(forward.Modules.Reverse().ToArray());

        Assert.Equal(format.Write(forward), format.Write(reverse));
    }

    [Fact]
    public void StoredModuleAndIndexOrderAreSortedRegardlessOfModelOrder()
    {
        var format = NativeLibraryRoundTripTests.CreateFormat();
        var archive = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("zebra", LibraryFixtures.CreateObject(new[] { "ZULU", "ALPHA" })),
            LibraryFixtures.Module("apple", LibraryFixtures.CreateObject(new[] { "MIKE" })),
        });

        var file = format.Write(archive);
        var sections = LibraryFileEncoding.WalkSections(file);
        var names = LibraryFileEncoding.DecodeModuleNames(
            file, sections.Single(section => section.Kind == LibraryFileEncoding.SectionModules));
        var entries = LibraryFileEncoding.DecodeIndexEntries(
            file, sections.Single(section => section.Kind == LibraryFileEncoding.SectionIndex));

        Assert.Equal(new[] { "apple", "zebra" }, names);
        Assert.Equal(new[] { "ALPHA", "MIKE", "ZULU" }, entries.Select(entry => entry.Symbol).ToArray());
    }
}
