using OhmKitten.Library.Domain;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class NativeLibraryMalformedTests
{
    [Fact]
    public void EmptyInputIsTruncated()
    {
        var result = NativeLibraryRoundTripTests.CreateFormat().Read(Array.Empty<byte>());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_TRUNCATED", result.Error.Code);
    }

    [Fact]
    public void ObjectMagicIsRejected()
    {
        var file = ValidFile();
        file[3] = (byte)'O';
        LibraryFileEncoding.RefreshCrc(file);

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(file);

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_MAGIC", result.Error.Code);
    }

    [Fact]
    public void TruncatedTailIsRejected()
    {
        // Cut ten payload bytes plus the checksum, then re-seal: the CRC passes
        // and the section walk runs into the cut end.
        var file = ValidFile();
        var cut = file[..^(4 + 10)].Concat(new byte[sizeof(uint)]).ToArray();
        LibraryFileEncoding.RefreshCrc(cut);

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(cut);

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_TRUNCATED", result.Error.Code);
    }

    [Fact]
    public void OverlongSectionIsRejected()
    {
        var file = ValidFile();
        var headerEnd = LibraryFileEncoding.HeaderEnd(file);
        var declared = LibraryFileEncoding.ReadUInt32(file, headerEnd + sizeof(ushort));
        LibraryFileEncoding.WriteUInt32(file.AsSpan(headerEnd + sizeof(ushort)), declared + 100);
        LibraryFileEncoding.RefreshCrc(file);

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(file);

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_TRUNCATED", result.Error.Code);
    }

    [Fact]
    public void UnknownVersionIsRejected()
    {
        var builder = ValidBuilder();
        builder.Version = 2;

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_VERSION", result.Error.Code);
    }

    [Fact]
    public void ReservedFlagsAreRejected()
    {
        var builder = ValidBuilder();
        builder.Flags = 0x0001;

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_FLAGS", result.Error.Code);
    }

    [Fact]
    public void CorruptedBodyIsRejected()
    {
        var file = ValidFile();
        file[LibraryFileEncoding.HeaderEnd(file) + 7] ^= 0xFF;

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(file);

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_CRC_MISMATCH", result.Error.Code);
    }

    [Fact]
    public void DuplicateModulesSectionIsRejected()
    {
        var builder = ValidBuilder();
        builder.AddSection(LibraryFileEncoding.SectionModules, Array.Empty<byte>());

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_DUPLICATE_SECTION", result.Error.Code);
    }

    [Fact]
    public void ModulesWithoutIndexIsRejected()
    {
        var builder = new LibraryFileBuilder();
        builder.AddSection(LibraryFileEncoding.SectionModules, LibraryFixtures.ModulesPayload());

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_MISSING_SECTION", result.Error.Code);
    }

    [Fact]
    public void IndexWithoutModulesIsRejected()
    {
        var builder = new LibraryFileBuilder();
        builder.AddSection(LibraryFileEncoding.SectionIndex, LibraryFixtures.IndexPayload());

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_MISSING_SECTION", result.Error.Code);
    }

    [Fact]
    public void UnknownSectionIsSkipped()
    {
        var builder = ValidBuilder();
        builder.AddSection(0x0099, new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsSuccess);
        Assert.Equal("video", result.Value.Modules.Single().ModuleName);
    }

    [Fact]
    public void ShortModulesPayloadIsRejected()
    {
        var builder = new LibraryFileBuilder();
        builder.AddSection(LibraryFileEncoding.SectionModules, new byte[] { 0x01, 0x00 });
        builder.AddSection(LibraryFileEncoding.SectionIndex, LibraryFixtures.IndexPayload());

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_SECTION_LENGTH", result.Error.Code);
    }

    [Fact]
    public void TrailingBytesInModulesPayloadAreRejected()
    {
        var codec = new FakeSourceObjectCodec();
        var member = codec.Encode(LibraryFixtures.CreateObject(new[] { "START" }));
        var payload = LibraryFixtures.ModulesPayload(("video", member)).Concat(new byte[] { 0x00 }).ToArray();
        var builder = new LibraryFileBuilder();
        builder.AddSection(LibraryFileEncoding.SectionModules, payload);
        builder.AddSection(LibraryFileEncoding.SectionIndex, LibraryFixtures.IndexPayload(("START", 0)));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_SECTION_LENGTH", result.Error.Code);
    }

    [Fact]
    public void TrailingBytesInIndexPayloadAreRejected()
    {
        var builder = ValidBuilder(extraIndexTail: new byte[] { 0x00 });

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_SECTION_LENGTH", result.Error.Code);
    }

    [Fact]
    public void InvalidUtf8ModuleNameIsRejected()
    {
        var codec = new FakeSourceObjectCodec();
        var member = codec.Encode(LibraryFixtures.CreateObject(new[] { "START" }));
        var sink = new LibraryFileSink();
        sink.WriteUInt32(1);
        sink.WriteRawString(new byte[] { 0xFF, 0xFE });
        sink.WriteLengthPrefixedBytes(member);
        var builder = new LibraryFileBuilder();
        builder.AddSection(LibraryFileEncoding.SectionModules, sink.ToArray());
        builder.AddSection(LibraryFileEncoding.SectionIndex, LibraryFixtures.IndexPayload(("START", 0)));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_STRING", result.Error.Code);
    }

    [Fact]
    public void InvalidUtf8IndexNameIsRejected()
    {
        var codec = new FakeSourceObjectCodec();
        var member = codec.Encode(LibraryFixtures.CreateObject(new[] { "START" }));
        var sink = new LibraryFileSink();
        sink.WriteUInt32(1);
        sink.WriteRawString(new byte[] { 0xFF, 0xFE });
        sink.WriteUInt32(0);
        var builder = new LibraryFileBuilder();
        builder.AddSection(LibraryFileEncoding.SectionModules, LibraryFixtures.ModulesPayload(("video", member)));
        builder.AddSection(LibraryFileEncoding.SectionIndex, sink.ToArray());

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_STRING", result.Error.Code);
    }

    [Fact]
    public void OutOfRangeIndexPositionIsRejected()
    {
        var codec = new FakeSourceObjectCodec();
        var member = codec.Encode(LibraryFixtures.CreateObject(new[] { "START" }));
        var builder = new LibraryFileBuilder();
        builder.AddSection(LibraryFileEncoding.SectionModules, LibraryFixtures.ModulesPayload(("video", member)));
        builder.AddSection(LibraryFileEncoding.SectionIndex, LibraryFixtures.IndexPayload(("START", 7)));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_VALUE", result.Error.Code);
    }

    [Fact]
    public void SwappedIndexPositionIsRejected()
    {
        var codec = new FakeSourceObjectCodec();
        var first = codec.Encode(LibraryFixtures.CreateObject(new[] { "AAA" }));
        var second = codec.Encode(LibraryFixtures.CreateObject(new[] { "ZZZ" }));
        var builder = new LibraryFileBuilder();
        builder.AddSection(
            LibraryFileEncoding.SectionModules,
            LibraryFixtures.ModulesPayload(("one", first), ("two", second)));
        builder.AddSection(
            LibraryFileEncoding.SectionIndex,
            LibraryFixtures.IndexPayload(("AAA", 1), ("ZZZ", 0)));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_INDEX", result.Error.Code);
    }

    [Fact]
    public void UnsortedIndexIsRejected()
    {
        // Two entries deliberately out of ordinal order.
        var codec = new FakeSourceObjectCodec();
        var member = codec.Encode(LibraryFixtures.CreateObject(new[] { "ALPHA", "ZULU" }));
        var rebuilt = new LibraryFileBuilder();
        rebuilt.AddSection(
            LibraryFileEncoding.SectionModules, LibraryFixtures.ModulesPayload(("video", member)));
        rebuilt.AddSection(
            LibraryFileEncoding.SectionIndex,
            LibraryFixtures.IndexPayload(("ZULU", 0), ("ALPHA", 0)));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(rebuilt.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_INDEX", result.Error.Code);
    }

    [Fact]
    public void PhantomIndexEntryIsRejected()
    {
        var builder = ValidBuilder(extraIndexEntry: ("GHOST", 0));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_BAD_INDEX", result.Error.Code);
    }

    [Fact]
    public void DuplicateModuleNamesAreRejected()
    {
        var codec = new FakeSourceObjectCodec();
        var first = codec.Encode(LibraryFixtures.CreateObject(new[] { "AAA" }));
        var second = codec.Encode(LibraryFixtures.CreateObject(new[] { "ZZZ" }));
        var builder = new LibraryFileBuilder();
        builder.AddSection(
            LibraryFileEncoding.SectionModules,
            LibraryFixtures.ModulesPayload(("video", first), ("video", second)));
        builder.AddSection(
            LibraryFileEncoding.SectionIndex,
            LibraryFixtures.IndexPayload(("AAA", 0), ("ZZZ", 1)));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_INVALID_MODEL", result.Error.Code);
    }

    [Fact]
    public void DuplicatePublicsAcrossMembersAreRejected()
    {
        var codec = new FakeSourceObjectCodec();
        var first = codec.Encode(LibraryFixtures.CreateObject(new[] { "SHARED" }));
        var second = codec.Encode(LibraryFixtures.CreateObject(new[] { "SHARED" }));
        var builder = new LibraryFileBuilder();
        builder.AddSection(
            LibraryFileEncoding.SectionModules,
            LibraryFixtures.ModulesPayload(("one", first), ("two", second)));
        builder.AddSection(
            LibraryFileEncoding.SectionIndex,
            LibraryFixtures.IndexPayload(("SHARED", 0), ("SHARED", 1)));

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("LIB_INVALID_MODEL", result.Error.Code);
    }

    [Fact]
    public void MemberDecodeFailurePropagatesUnchanged()
    {
        var builder = new LibraryFileBuilder();
        builder.AddSection(
            LibraryFileEncoding.SectionModules,
            LibraryFixtures.ModulesPayload(("video", new byte[] { 0x00, 0x01, 0x02 })));
        builder.AddSection(LibraryFileEncoding.SectionIndex, LibraryFixtures.IndexPayload());

        var result = NativeLibraryRoundTripTests.CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("FAKE_BAD_MAGIC", result.Error.Code);
    }

    private static byte[] ValidFile() => ValidBuilder().Build();

    private static LibraryFileBuilder ValidBuilder(
        byte[]? extraIndexTail = null,
        (string Symbol, uint Position)? extraIndexEntry = null)
    {
        var codec = new FakeSourceObjectCodec();
        var member = codec.Encode(LibraryFixtures.CreateObject(new[] { "START" }));
        var entries = new List<(string Symbol, uint Position)> { ("START", 0) };
        if (extraIndexEntry.HasValue)
        {
            entries.Add(extraIndexEntry.Value);
        }

        var index = LibraryFixtures.IndexPayload(entries.ToArray());
        if (extraIndexTail is not null)
        {
            index = index.Concat(extraIndexTail).ToArray();
        }

        var builder = new LibraryFileBuilder();
        builder.AddSection(
            LibraryFileEncoding.SectionModules, LibraryFixtures.ModulesPayload(("video", member)));
        builder.AddSection(LibraryFileEncoding.SectionIndex, index);
        return builder;
    }
}
