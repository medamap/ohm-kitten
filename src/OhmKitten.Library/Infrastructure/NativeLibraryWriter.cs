using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;

namespace OhmKitten.Library.Infrastructure;

/// <summary>Serializes a library archive to the native OHML byte layout.</summary>
/// <remarks>
/// Modules are sorted by name and index entries by symbol (both ordinal), so
/// the same archive content always yields the same bytes regardless of the
/// model order the caller built.
/// </remarks>
internal static class NativeLibraryWriter
{
    public static byte[] Write(LibraryArchive archive, ISourceObjectCodec codec)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(codec);

        var modules = archive.Modules
            .OrderBy(module => module.ModuleName, StringComparer.Ordinal)
            .ToArray();

        var output = new LibraryFormatWriter();
        output.WriteBytes(LibraryFormatConstants.Magic);
        output.WriteUInt16(LibraryFormatConstants.FormatVersion);
        output.WriteUInt16(0);

        if (modules.Length != 0)
        {
            WriteModules(output, modules, codec);
            WriteIndex(output, modules);
        }

        var body = output.ToArray();
        output.WriteUInt32(LibraryCrc32.Compute(body));
        return output.ToArray();
    }

    private static void WriteModules(
        LibraryFormatWriter output,
        LibraryModule[] modules,
        ISourceObjectCodec codec)
    {
        var payload = new LibraryFormatWriter();
        payload.WriteUInt32((uint)modules.Length);
        foreach (var module in modules)
        {
            payload.WriteString(module.ModuleName);
            payload.WriteLengthPrefixedBytes(codec.Encode(module.SourceObject));
        }

        WriteSection(output, LibraryFormatConstants.SectionModules, payload.ToArray());
    }

    private static void WriteIndex(LibraryFormatWriter output, LibraryModule[] modules)
    {
        var entries = new List<(string Symbol, uint Position)>();
        for (var position = 0; position < modules.Length; position++)
        {
            foreach (var symbol in modules[position].SourceObject.PublicSymbols)
            {
                entries.Add((symbol.Name, (uint)position));
            }
        }

        entries.Sort((left, right) => string.Compare(left.Symbol, right.Symbol, StringComparison.Ordinal));

        var payload = new LibraryFormatWriter();
        payload.WriteUInt32((uint)entries.Count);
        foreach (var (symbol, position) in entries)
        {
            payload.WriteString(symbol);
            payload.WriteUInt32(position);
        }

        WriteSection(output, LibraryFormatConstants.SectionIndex, payload.ToArray());
    }

    private static void WriteSection(LibraryFormatWriter output, ushort kind, byte[] payload)
    {
        output.WriteUInt16(kind);
        output.WriteUInt32((uint)payload.Length);
        output.WriteBytes(payload);
    }
}
