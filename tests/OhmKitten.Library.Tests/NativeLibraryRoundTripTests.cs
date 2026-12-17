using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Library.Domain;
using OhmKitten.Library.Infrastructure;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class NativeLibraryRoundTripTests
{
    [Fact]
    public void EmptyArchiveRoundTrips()
    {
        var format = CreateFormat();

        var file = format.Write(new LibraryArchive(Array.Empty<LibraryModule>()));
        var decoded = format.Read(file);

        Assert.True(decoded.IsSuccess);
        Assert.Empty(decoded.Value.Modules);
        Assert.Empty(decoded.Value.Index);
    }

    [Fact]
    public void RichArchiveRoundTrips()
    {
        var format = CreateFormat();
        var archive = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateRichObject()),
            LibraryFixtures.Module("audio", LibraryFixtures.CreateObject(
                new[] { "PLAY", "STOP" }, new[] { "TIMER" })),
        });

        var decoded = format.Read(format.Write(archive));

        Assert.True(decoded.IsSuccess);
        // The writer stores modules name-sorted; compare in stored order.
        LibraryAssertions.AssertEqualModules(
            archive.Modules.OrderBy(module => module.ModuleName, StringComparer.Ordinal).ToArray(),
            decoded.Value.Modules);
        Assert.Equal(archive.Index, decoded.Value.Index);
    }

    [Fact]
    public void ModelOrderIsNormalizedToNameOrder()
    {
        var format = CreateFormat();
        var archive = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("zebra", LibraryFixtures.CreateObject(new[] { "Z" })),
            LibraryFixtures.Module("apple", LibraryFixtures.CreateObject(new[] { "A" })),
        });

        var decoded = format.Read(format.Write(archive));

        Assert.True(decoded.IsSuccess);
        Assert.Equal(
            new[] { "apple", "zebra" },
            decoded.Value.Modules.Select(module => module.ModuleName).ToArray());
    }

    [Fact]
    public void StoredLayoutIsModulesThenIndexWithValidCrc()
    {
        var format = CreateFormat();
        var archive = new LibraryArchive(new[]
        {
            LibraryFixtures.Module("video", LibraryFixtures.CreateObject(new[] { "START" })),
        });

        var file = format.Write(archive);

        Assert.Equal(new byte[] { (byte)'O', (byte)'H', (byte)'M', (byte)'L' }, file[..4]);
        var sections = LibraryFileEncoding.WalkSections(file);
        Assert.Equal(
            new ushort[] { LibraryFileEncoding.SectionModules, LibraryFileEncoding.SectionIndex },
            sections.Select(section => section.Kind).ToArray());
        var stored = LibraryFileEncoding.ReadUInt32(file, file.Length - sizeof(uint));
        Assert.Equal(LibraryFileEncoding.Crc32(file.AsSpan(0, file.Length - sizeof(uint))), stored);
    }

    [Fact]
    public void StoredIndexEntriesPointAtSortedModulePositions()
    {
        var format = CreateFormat();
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
        Assert.Equal(
            new[] { ("ALPHA", 1u), ("MIKE", 0u), ("ZULU", 1u) },
            entries);
    }

    [Fact]
    public void EmptyArchiveOmitsBothSections()
    {
        var format = CreateFormat();

        var file = format.Write(new LibraryArchive(Array.Empty<LibraryModule>()));

        Assert.Empty(LibraryFileEncoding.WalkSections(file));
    }

    [Fact]
    public void WriteRejectsNullArchive()
    {
        var format = CreateFormat();

        Assert.Throws<ArgumentNullException>(() => format.Write(null!));
    }

    internal static ILibraryFormat CreateFormat()
    {
        var services = new ServiceCollection().AddLibrary();
        services.AddSingleton<ISourceObjectCodec, FakeSourceObjectCodec>();
        return services.BuildServiceProvider().GetRequiredService<ILibraryFormat>();
    }
}
