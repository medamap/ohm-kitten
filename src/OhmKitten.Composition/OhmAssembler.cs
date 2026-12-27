using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.AssemblerCore.Presentation;
using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.Options.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Top-level public facade for assembling dynamic sources, linking source objects,
/// and managing library archives (design v1.0 §8.1).
/// Instances are immutable and thread-safe; every call runs an isolated stateless
/// session with no hot-start symbol carry-over (Q8).
/// </summary>
public sealed class OhmAssembler : IDisposable
{
    private readonly ServiceProvider? _ownedProvider;
    private readonly IAssemblerFacade _facade;
    private readonly IAssemblySession _session;
    private readonly ILinker _linker;
    private readonly ICpuPackRegistry _packRegistry;

    private OhmAssembler(
        ServiceProvider? ownedProvider,
        IAssemblerFacade facade,
        IAssemblySession session,
        ILinker linker,
        IOhmLibraryOperations library,
        ISourceObjectCodec objectCodec,
        ICpuPackRegistry packRegistry)
    {
        _ownedProvider = ownedProvider;
        _facade = facade ?? throw new ArgumentNullException(nameof(facade));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _linker = linker ?? throw new ArgumentNullException(nameof(linker));
        Library = library ?? throw new ArgumentNullException(nameof(library));
        ObjectCodec = objectCodec;
        _packRegistry = packRegistry ?? throw new ArgumentNullException(nameof(packRegistry));
    }

    /// <summary>Library archive creation, update, opening, writing, and selection operations.</summary>
    public IOhmLibraryOperations Library { get; }

    /// <summary>Native object codec shared with the librarian.</summary>
    public ISourceObjectCodec ObjectCodec { get; }

    /// <summary>Underlying Core presentation facade wired to the composition root.</summary>
    public IAssemblerFacade Facade => _facade;

    /// <summary>Registered CPU pack identifiers in ordinal order.</summary>
    public IReadOnlyList<string> RegisteredCpuIds => _packRegistry.RegisteredCpuIds;

    /// <summary>Creates a configured, immutable <see cref="OhmAssembler"/> instance (design v1.0 §8.1).</summary>
    public static OhmAssembler Create(Action<OhmAssemblerBuilder>? configure = null)
    {
        var builder = new OhmAssemblerBuilder();
        configure?.Invoke(builder);

        var services = new ServiceCollection();
        services.AddOhmComposition(builder.CpuPacks);
        foreach (var serviceConfigurator in builder.ServiceConfigurators)
        {
            serviceConfigurator(services);
        }

        var provider = services.BuildServiceProvider();
        try
        {
            return new OhmAssembler(
                ownedProvider: provider,
                facade: provider.GetRequiredService<IAssemblerFacade>(),
                session: provider.GetRequiredService<IAssemblySession>(),
                linker: provider.GetRequiredService<ILinker>(),
                library: provider.GetRequiredService<IOhmLibraryOperations>(),
                objectCodec: provider.GetRequiredService<ISourceObjectCodec>(),
                packRegistry: provider.GetRequiredService<ICpuPackRegistry>());
        }
        catch
        {
            provider.Dispose();
            throw;
        }
    }

    /// <summary>Assembles a named source set into placed bytes and structured diagnostics.</summary>
    public AssemblyResult Assemble(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssembleOptions? options = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var config = SessionOptionsMapper.ToSessionConfiguration(options ?? new AssembleOptions());
        return _facade.Assemble(sources, entrySource, config, interactivePort);
    }

    /// <summary>Assembles sources from <paramref name="sourceStore"/> into placed bytes and diagnostics.</summary>
    public AssemblyResult Assemble(
        ISourceStore sourceStore,
        string entrySource,
        AssembleOptions? options = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sourceStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var config = SessionOptionsMapper.ToSessionConfiguration(options ?? new AssembleOptions());
        return _facade.Assemble(sourceStore, entrySource, config, interactivePort);
    }

    /// <summary>Assembles a single dynamically generated source string directly in memory.</summary>
    public AssemblyResult Assemble(
        string source,
        string entrySource = "main",
        AssembleOptions? options = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var config = SessionOptionsMapper.ToSessionConfiguration(options ?? new AssembleOptions());
        return _facade.Assemble(source, entrySource, config, interactivePort);
    }

    /// <summary>Assembles a named source set into an unlinked <see cref="SourceObject"/>.</summary>
    public Result<SourceObject> AssembleToObject(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssembleOptions? options = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var config = SessionOptionsMapper.ToSessionConfiguration(options ?? new AssembleOptions());
        return _facade.AssembleToObject(sources, entrySource, config, interactivePort);
    }

    /// <summary>Assembles sources from <paramref name="sourceStore"/> into an unlinked <see cref="SourceObject"/>.</summary>
    public Result<SourceObject> AssembleToObject(
        ISourceStore sourceStore,
        string entrySource,
        AssembleOptions? options = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sourceStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var config = SessionOptionsMapper.ToSessionConfiguration(options ?? new AssembleOptions());
        return _facade.AssembleToObject(sourceStore, entrySource, config, interactivePort);
    }

    /// <summary>Assembles a single dynamically generated source string into an unlinked <see cref="SourceObject"/>.</summary>
    public Result<SourceObject> AssembleToObject(
        string source,
        string entrySource = "main",
        AssembleOptions? options = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var config = SessionOptionsMapper.ToSessionConfiguration(options ?? new AssembleOptions());
        return _facade.AssembleToObject(
            NamedSourceSetStore.FromSingleSource(entrySource, source),
            entrySource,
            config,
            interactivePort);
    }

    /// <summary>Links named source objects according to <paramref name="options"/>.</summary>
    public Result<LinkedOutput> Link(
        IReadOnlyList<NamedSourceObject> objects,
        LinkOptions options)
    {
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentNullException.ThrowIfNull(options);

        return _linker.Link(objects, SessionOptionsMapper.ToLinkRequest(options));
    }

    /// <summary>
    /// Links named source objects while pulling only transitively referenced modules
    /// from <paramref name="libraries"/>.
    /// </summary>
    public Result<LinkedOutput> Link(
        IReadOnlyList<NamedSourceObject> objects,
        LinkOptions options,
        IReadOnlyList<LibraryArchive> libraries)
    {
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(libraries);

        var combined = new List<NamedSourceObject>(objects.Count);
        var includedNames = new HashSet<string>(StringComparer.Ordinal);
        var definedSymbols = new HashSet<string>(StringComparer.Ordinal);
        var externalSeeds = new List<string>();
        var seenExternals = new HashSet<string>(StringComparer.Ordinal);

        foreach (var obj in objects)
        {
            if (obj is null)
            {
                throw new ArgumentException("Link objects must not contain null items.", nameof(objects));
            }

            combined.Add(obj);
            includedNames.Add(obj.SourceName);
            RecordDefinitions(obj.SourceObject, definedSymbols);
            RecordExternals(obj.SourceObject, externalSeeds, seenExternals);
        }

        foreach (var archive in libraries)
        {
            if (archive is null)
            {
                throw new ArgumentException("Library archives must not contain null items.", nameof(libraries));
            }

            var unresolved = new List<string>();
            foreach (var name in externalSeeds)
            {
                if (!definedSymbols.Contains(name))
                {
                    unresolved.Add(name);
                }
            }

            if (unresolved.Count == 0)
            {
                break;
            }

            var selected = Library.Select(archive, unresolved);
            if (selected.IsFailure)
            {
                return Result<LinkedOutput>.Failure(selected.Error);
            }

            foreach (var module in selected.Value)
            {
                if (!includedNames.Add(module.ModuleName))
                {
                    continue;
                }

                combined.Add(new NamedSourceObject(module.ModuleName, module.SourceObject));
                RecordDefinitions(module.SourceObject, definedSymbols);
                RecordExternals(module.SourceObject, externalSeeds, seenExternals);
            }
        }

        return _linker.Link(combined, SessionOptionsMapper.ToLinkRequest(options));
    }

    /// <summary>
    /// Mediates switch ? (ConfirmBeforeSave) through the Q6 interactive port.
    /// Returns true immediately when switch ? is not enabled.
    /// </summary>
    public bool ConfirmSave(
        string targetName,
        AssembleOptions? options = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);

        var config = SessionOptionsMapper.ToSessionConfiguration(options ?? new AssembleOptions());
        return _session.ConfirmSave(targetName, config, interactivePort);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _ownedProvider?.Dispose();
    }

    private static void RecordDefinitions(SourceObject sourceObject, HashSet<string> definedSymbols)
    {
        foreach (var pub in sourceObject.PublicSymbols)
        {
            definedSymbols.Add(pub.Name);
        }

        foreach (var segment in sourceObject.Segments)
        {
            if (segment.Placement.Kind == SegmentPlacementKind.Relocatable
                && !string.IsNullOrEmpty(segment.Placement.EntryLabel))
            {
                definedSymbols.Add(segment.Placement.EntryLabel);
            }
        }
    }

    private static void RecordExternals(
        SourceObject sourceObject,
        List<string> externalSeeds,
        HashSet<string> seenExternals)
    {
        foreach (var ext in sourceObject.ExternalReferences)
        {
            if (seenExternals.Add(ext.Name))
            {
                externalSeeds.Add(ext.Name);
            }
        }
    }
}
