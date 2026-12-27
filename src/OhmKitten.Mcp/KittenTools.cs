using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Composition;
using OhmKitten.Library.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.Options.Domain;

namespace OhmKitten.Mcp;

public record Module(string Name, string ObjectBase64);
public record Placement(string Name, ushort? Origin = null, int Alignment = 1);
public record AssemblySettings(bool Modern = false, bool StrictNamespaces = false,
    bool? AllowLowerCaseMnemonics = null, bool? AllowMultiStatement = null,
    bool? StopBatchOnError = null, bool? MultiplicativePrecedence = null)
{
    internal AssembleOptions Options => new()
    {
        Mode = Modern ? AssemblyMode.Modern : AssemblyMode.Traditional,
        StrictNamespaces = StrictNamespaces,
        AllowLowerCaseMnemonics = AllowLowerCaseMnemonics,
        AllowMultiStatement = AllowMultiStatement,
        StopBatchOnError = StopBatchOnError,
        MultiplicativePrecedence = MultiplicativePrecedence
    };
}

public record LinkSettings(string Mode = "c", string? FirstSourceName = null,
    string[]? ConcatenationOrder = null, string? EntryLabel = null, ushort? EntryAddress = null,
    Placement[]? NamespacePlacements = null, bool ForceTraditional = false)
{
    private static Address? AddressOf(ushort? value) => value is ushort n ? new Address(n) : null;

    internal LinkOptions Options()
    {
        if (Mode is not { Length: 1 } || !LinkModeCodes.TryFromCode(Mode[0], out var mode))
            throw new ArgumentException("Expected a link mode from a to d.");
        return new LinkOptions(mode, FirstSourceName, ConcatenationOrder, EntryLabel, AddressOf(EntryAddress))
        {
            NamespacePlacements = (NamespacePlacements ?? []).Select(p => p is null
                ? throw new ArgumentException("Missing placement.")
                : new NamespacePlacement(p.Name, AddressOf(p.Origin), p.Alignment)).ToArray(),
            ForceTraditional = ForceTraditional
        };
    }
}

[McpServerToolType]
public sealed class KittenTools(OhmAssembler assembler)
{
    public static OhmAssembler CreateAssembler()
    {
        using var reader = new StreamReader(typeof(KittenTools).Assembly.GetManifestResourceStream("z80.pack.json")!);
        return CpuPackAssemblerFactory.Create(reader.ReadToEnd());
    }

    private record Issue(string Severity, string Code, string Message, SourceLocation? Location = null);

    private static CallToolResult Reply(object? data, IEnumerable<Issue>? diagnostics = null,
        Interaction? interaction = null)
    {
        var json = JsonSerializer.SerializeToElement(new
        {
            success = data != null, data, diagnostics = diagnostics ?? [], prompts = interaction?.Pending ?? []
        }, JsonSerializerOptions.Web);
        return new CallToolResult
        {
            IsError = false,
            StructuredContent = json,
            Content = [new TextContentBlock { Text = json.GetRawText() }]
        };
    }

    private static CallToolResult Failure(Error error, Interaction? interaction = null) =>
        Reply(null, [new Issue("error", error.Code, error.Message)], interaction);

    private static CallToolResult Validate(Func<CallToolResult> run)
    {
        try { return run(); }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            return Failure(new Error("INVALID_INPUT", e.Message));
        }
    }

    private static object Images(IEnumerable<PlacedImage> images) =>
        images.Select(i => new { startAddress = i.StartAddress.Value, bytesBase64 = i.Bytes });

    [McpServerTool(Name = "assemble"), Description("Assemble Z80 source into addressed base64 images and session symbols.")]
    public CallToolResult Assemble(string source, McpServer? server = null, string entrySource = "main",
        AssemblySettings? options = null, CancellationToken cancellation = default) =>
        RunAssembly(source, server, entrySource, options, cancellation, false);

    private CallToolResult RunAssembly(string source, McpServer? server, string entrySource,
        AssemblySettings? options, CancellationToken cancellation, bool symbolsOnly) => Validate(() =>
    {
        var interaction = new Interaction(server, cancellation);
        var result = assembler.Assemble(source, entrySource, options?.Options, interaction);
        object? data = !result.Success ? null : symbolsOnly ? new { result.Symbols }
            : new { images = Images(result.PlacedImages), result.Symbols };
        return Reply(data, result.Diagnostics.Select(d =>
            new Issue(d.IsWarning ? "warning" : "error", d.Code.Value, d.Message, d.Location)), interaction);
    });

    [McpServerTool(Name = "assemble_to_object"), Description("Assemble Z80 source to an unlinked native object (objectBase64).")]
    public CallToolResult AssembleToObject(string source, McpServer? server = null, string entrySource = "main",
        AssemblySettings? options = null, CancellationToken cancellation = default) => Validate(() =>
    {
        var interaction = new Interaction(server, cancellation);
        var result = assembler.AssembleToObject(source, entrySource, options?.Options, interaction);
        return result.IsFailure ? Failure(result.Error, interaction)
            : Reply(new { objectBase64 = assembler.ObjectCodec.Encode(result.Value) }, interaction: interaction);
    });

    private Result<SourceObject> Decode(string encoded) =>
        assembler.ObjectCodec.Decode(Convert.FromBase64String(encoded));

    private CallToolResult WithModules(Module[] objects, Func<List<LibraryModule>, CallToolResult> run) => Validate(() =>
    {
        if (objects is not { Length: > 0 }) throw new ArgumentException("Supply at least one object.");
        var modules = new List<LibraryModule>();
        foreach (var item in objects)
        {
            ArgumentNullException.ThrowIfNull(item);
            var decoded = Decode(item.ObjectBase64);
            if (decoded.IsFailure) return Failure(decoded.Error);
            modules.Add(new LibraryModule(item.Name, decoded.Value));
        }
        return run(modules);
    });

    [McpServerTool(Name = "link"), Description("Link named native objects to addressed base64 images. Modes a ignore single ORG, b single base, c respect ORGs (default), d ignore all ORGs.")]
    public CallToolResult Link(Module[] objects, LinkSettings? options = null) => WithModules(objects, modules =>
    {
        var linked = assembler.Link(modules.Select(m => new NamedSourceObject(m.ModuleName, m.SourceObject)).ToArray(),
            (options ?? new()).Options());
        if (linked.IsFailure) return Failure(linked.Error);
        var output = linked.Value;
        return Reply(new { images = Images(output.Images), output.Symbols, entryPoint = output.EntryPoint?.Value });
    });

    [McpServerTool(Name = "library_create"), Description("Create a base64 archive from named native objects.")]
    public CallToolResult LibraryCreate(Module[] objects) => WithModules(objects, modules =>
    {
        var created = assembler.Library.Create(modules);
        return created.IsFailure ? Failure(created.Error)
            : Reply(new { archiveBase64 = assembler.Library.Write(created.Value) });
    });

    private CallToolResult WithArchive(string archiveBase64, Func<LibraryArchive, CallToolResult> run) => Validate(() =>
    {
        var archive = assembler.Library.Open(Convert.FromBase64String(archiveBase64));
        return archive.IsFailure ? Failure(archive.Error) : run(archive.Value);
    });

    [McpServerTool(Name = "library_add"), Description("Add named native objects to a base64 archive. Duplicate module names or public symbols fail the update.")]
    public CallToolResult LibraryAdd(string archiveBase64, Module[] objects) =>
        WithArchive(archiveBase64, archive => WithModules(objects, modules =>
        {
            foreach (var module in modules)
            {
                var added = assembler.Library.Add(archive, module);
                if (added.IsFailure) return Failure(added.Error);
                archive = added.Value;
            }
            return Reply(new { archiveBase64 = assembler.Library.Write(archive) });
        }));

    [McpServerTool(Name = "library_list"), Description("List module names and the archive export index.")]
    public CallToolResult LibraryList(string archiveBase64) => WithArchive(archiveBase64,
        archive => Reply(new { modules = archive.Modules.Select(m => m.ModuleName), archive.Index }));

    [McpServerTool(Name = "library_extract"), Description("Extract one named module as a native base64 object.")]
    public CallToolResult LibraryExtract(string archiveBase64, string name) => WithArchive(archiveBase64, archive =>
    {
        var module = archive.Modules.FirstOrDefault(m => m.ModuleName == name);
        return module == null ? Failure(new Error("MODULE_NOT_FOUND", $"No module named '{name}'."))
            : Reply(new { name, objectBase64 = assembler.ObjectCodec.Encode(module.SourceObject) });
    });

    [McpServerTool(Name = "get_symbols"), Description("Supply either source for session symbols or objectBase64 for exports and external references.")]
    public CallToolResult GetSymbols(McpServer? server = null, string? source = null, string? objectBase64 = null,
        string entrySource = "main", AssemblySettings? options = null, CancellationToken cancellation = default) => Validate(() =>
    {
        if ((source == null) == (objectBase64 == null)) throw new ArgumentException("Supply exactly one input.");
        if (source != null) return RunAssembly(source, server, entrySource, options, cancellation, true);
        var decoded = Decode(objectBase64!);
        if (decoded.IsFailure) return Failure(decoded.Error);
        return Reply(new
        {
            symbols = decoded.Value.PublicSymbols.Select(s => new { s.Name, value = (object)s.Value }),
            externals = decoded.Value.ExternalReferences.Select(e => e.Name)
        });
    });
}
