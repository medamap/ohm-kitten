using System.Buffers.Binary;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;

namespace OhmKitten.Library.Infrastructure;

/// <summary>Decodes a library archive from the native OHML byte layout.</summary>
/// <remarks>
/// The stored index is checked redundancy: the reader rebuilds the expected
/// index from the decoded modules and rejects any deviation, so a hand-edited
/// or mis-sorted index never silently changes member resolution.
/// </remarks>
internal static class NativeLibraryReader
{
    public static Result<LibraryArchive> Read(ReadOnlySpan<byte> data, ISourceObjectCodec codec)
    {
        ArgumentNullException.ThrowIfNull(codec);

        if (data.Length < LibraryFormatConstants.Magic.Length + 2 * sizeof(ushort) + LibraryFormatConstants.ChecksumSize)
        {
            return Result<LibraryArchive>.Failure(LibraryFormatErrors.Truncated());
        }

        if (!data[..LibraryFormatConstants.Magic.Length].SequenceEqual(LibraryFormatConstants.Magic))
        {
            return Result<LibraryArchive>.Failure(LibraryFormatErrors.BadMagic());
        }

        var body = data[..^LibraryFormatConstants.ChecksumSize];
        var storedChecksum = BinaryPrimitives.ReadUInt32LittleEndian(data[^LibraryFormatConstants.ChecksumSize..]);
        if (LibraryCrc32.Compute(body) != storedChecksum)
        {
            return Result<LibraryArchive>.Failure(LibraryFormatErrors.CrcMismatch());
        }

        var header = ReadHeader(body, out var sectionsBody);
        if (header.IsFailure)
        {
            return Result<LibraryArchive>.Failure(header.Error);
        }

        var sections = WalkSections(sectionsBody);
        if (sections.IsFailure)
        {
            return Result<LibraryArchive>.Failure(sections.Error);
        }

        return BuildArchive(sections.Value, sectionsBody, codec);
    }

    private static Result<bool> ReadHeader(ReadOnlySpan<byte> body, out ReadOnlySpan<byte> sectionsBody)
    {
        sectionsBody = default;
        var reader = new LibraryFormatReader(body);
        if (!reader.TryReadBytes(LibraryFormatConstants.Magic.Length, out _)
            || !reader.TryReadUInt16(out var version)
            || !reader.TryReadUInt16(out var flags))
        {
            return Result<bool>.Failure(LibraryFormatErrors.Truncated());
        }

        if (version != LibraryFormatConstants.FormatVersion)
        {
            return Result<bool>.Failure(LibraryFormatErrors.BadVersion(version));
        }

        if ((flags & LibraryFormatConstants.FlagsReservedMask) != 0)
        {
            return Result<bool>.Failure(LibraryFormatErrors.BadFlags());
        }

        sectionsBody = body[reader.Position..];
        return Result<bool>.Success(true);
    }

    private static Result<List<Section>> WalkSections(ReadOnlySpan<byte> sectionsBody)
    {
        var sections = new List<Section>();
        var seenKinds = new HashSet<ushort>();
        var reader = new LibraryFormatReader(sectionsBody);

        while (reader.Remaining > 0)
        {
            if (!reader.TryReadUInt16(out var kind) || !reader.TryReadUInt32(out var length))
            {
                return Result<List<Section>>.Failure(LibraryFormatErrors.Truncated());
            }

            if (length > reader.Remaining)
            {
                return Result<List<Section>>.Failure(LibraryFormatErrors.Truncated());
            }

            var payloadOffset = reader.Position;
            if (!reader.TryReadBytes((int)length, out _))
            {
                return Result<List<Section>>.Failure(LibraryFormatErrors.Truncated());
            }

            if (!IsKnownKind(kind))
            {
                continue;
            }

            if (!seenKinds.Add(kind))
            {
                return Result<List<Section>>.Failure(LibraryFormatErrors.DuplicateSection(kind));
            }

            sections.Add(new Section(kind, payloadOffset, (int)length));
        }

        return Result<List<Section>>.Success(sections);
    }

    private static bool IsKnownKind(ushort kind) =>
        kind is LibraryFormatConstants.SectionModules or LibraryFormatConstants.SectionIndex;

    private static Result<LibraryArchive> BuildArchive(
        List<Section> sections,
        ReadOnlySpan<byte> sectionsBody,
        ISourceObjectCodec codec)
    {
        var modulesPresent = HasSection(sections, LibraryFormatConstants.SectionModules);
        var indexPresent = HasSection(sections, LibraryFormatConstants.SectionIndex);

        if (modulesPresent != indexPresent)
        {
            return Result<LibraryArchive>.Failure(modulesPresent
                ? LibraryFormatErrors.MissingSection("INDEX", "MODULES")
                : LibraryFormatErrors.MissingSection("MODULES", "INDEX"));
        }

        if (!modulesPresent)
        {
            return Result<LibraryArchive>.Success(new LibraryArchive(Array.Empty<LibraryModule>()));
        }

        var modules = DecodeModules(
            FindPayload(sections, sectionsBody, LibraryFormatConstants.SectionModules), codec);
        if (modules.IsFailure)
        {
            return Result<LibraryArchive>.Failure(modules.Error);
        }

        var index = DecodeIndex(
            FindPayload(sections, sectionsBody, LibraryFormatConstants.SectionIndex),
            modules.Value.Length);
        if (index.IsFailure)
        {
            return Result<LibraryArchive>.Failure(index.Error);
        }

        if (!IndexMatches(index.Value, modules.Value))
        {
            return Result<LibraryArchive>.Failure(LibraryFormatErrors.BadIndex());
        }

        try
        {
            return Result<LibraryArchive>.Success(new LibraryArchive(modules.Value));
        }
        catch (ArgumentException exception)
        {
            return Result<LibraryArchive>.Failure(LibraryFormatErrors.InvalidModel(exception.Message));
        }
    }

    private static ReadOnlySpan<byte> FindPayload(
        List<Section> sections,
        ReadOnlySpan<byte> sectionsBody,
        ushort kind)
    {
        foreach (var section in sections)
        {
            if (section.Kind == kind)
            {
                return sectionsBody.Slice(section.PayloadOffset, section.PayloadLength);
            }
        }

        return ReadOnlySpan<byte>.Empty;
    }

    private static bool HasSection(List<Section> sections, ushort kind)
    {
        foreach (var section in sections)
        {
            if (section.Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    private static Result<LibraryModule[]> DecodeModules(
        ReadOnlySpan<byte> payload,
        ISourceObjectCodec codec)
    {
        var reader = new LibraryFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<LibraryModule[]>.Failure(
                LibraryFormatErrors.BadSectionLength(LibraryFormatConstants.SectionModules));
        }

        var modules = new List<LibraryModule>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!reader.TryReadLengthPrefixedBytes(out var nameBytes)
                || !reader.TryReadLengthPrefixedBytes(out var objectBytes))
            {
                return Result<LibraryModule[]>.Failure(
                    LibraryFormatErrors.BadSectionLength(LibraryFormatConstants.SectionModules));
            }

            if (!LibraryFormatReader.TryDecodeUtf8(nameBytes, out var name))
            {
                return Result<LibraryModule[]>.Failure(LibraryFormatErrors.BadString());
            }

            var decoded = codec.Decode(objectBytes);
            if (decoded.IsFailure)
            {
                return Result<LibraryModule[]>.Failure(decoded.Error);
            }

            try
            {
                modules.Add(new LibraryModule(name, decoded.Value));
            }
            catch (ArgumentException exception)
            {
                return Result<LibraryModule[]>.Failure(LibraryFormatErrors.InvalidModel(exception.Message));
            }
        }

        if (reader.Remaining != 0)
        {
            return Result<LibraryModule[]>.Failure(
                LibraryFormatErrors.BadSectionLength(LibraryFormatConstants.SectionModules));
        }

        return Result<LibraryModule[]>.Success(modules.ToArray());
    }

    private static Result<List<(string Symbol, uint Position)>> DecodeIndex(
        ReadOnlySpan<byte> payload,
        int moduleCount)
    {
        var reader = new LibraryFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<List<(string Symbol, uint Position)>>.Failure(
                LibraryFormatErrors.BadSectionLength(LibraryFormatConstants.SectionIndex));
        }

        var entries = new List<(string Symbol, uint Position)>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!reader.TryReadLengthPrefixedBytes(out var nameBytes) || !reader.TryReadUInt32(out var position))
            {
                return Result<List<(string Symbol, uint Position)>>.Failure(
                    LibraryFormatErrors.BadSectionLength(LibraryFormatConstants.SectionIndex));
            }

            if (!LibraryFormatReader.TryDecodeUtf8(nameBytes, out var name))
            {
                return Result<List<(string Symbol, uint Position)>>.Failure(LibraryFormatErrors.BadString());
            }

            if (position >= moduleCount)
            {
                return Result<List<(string Symbol, uint Position)>>.Failure(
                    LibraryFormatErrors.BadValue($"index position {position} with {moduleCount} modules"));
            }

            entries.Add((name, position));
        }

        if (reader.Remaining != 0)
        {
            return Result<List<(string Symbol, uint Position)>>.Failure(
                LibraryFormatErrors.BadSectionLength(LibraryFormatConstants.SectionIndex));
        }

        return Result<List<(string Symbol, uint Position)>>.Success(entries);
    }

    private static bool IndexMatches(
        List<(string Symbol, uint Position)> stored,
        LibraryModule[] modules)
    {
        var expected = new List<(string Symbol, uint Position)>();
        for (var position = 0; position < modules.Length; position++)
        {
            foreach (var symbol in modules[position].SourceObject.PublicSymbols)
            {
                expected.Add((symbol.Name, (uint)position));
            }
        }

        expected.Sort((left, right) =>
        {
            var byName = string.Compare(left.Symbol, right.Symbol, StringComparison.Ordinal);
            return byName != 0 ? byName : left.Position.CompareTo(right.Position);
        });

        if (stored.Count != expected.Count)
        {
            return false;
        }

        for (var index = 0; index < stored.Count; index++)
        {
            if (!string.Equals(stored[index].Symbol, expected[index].Symbol, StringComparison.Ordinal)
                || stored[index].Position != expected[index].Position)
            {
                return false;
            }
        }

        return true;
    }

    private sealed record Section(ushort Kind, int PayloadOffset, int PayloadLength);
}
