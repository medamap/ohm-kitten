using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Linker.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Composition-root adapter implementing <see cref="ISessionImagePlacer"/> through
/// <see cref="ILinker"/> with <see cref="LinkPlacementMode.RespectAllOrg"/>
/// (design v1.0 §2.4: single-source assembly behaves identically to absolute assembly).
/// </summary>
internal sealed class LinkerSessionImagePlacer : ISessionImagePlacer
{
    private static readonly LinkRequest DefaultSingleObjectRequest = new(LinkPlacementMode.RespectAllOrg);

    private readonly ILinker _linker;

    private readonly LinkRequest _request;

    public LinkerSessionImagePlacer(ILinker linker, LinkRequest? request = null)
    {
        ArgumentNullException.ThrowIfNull(linker);
        _linker = linker;
        _request = request ?? DefaultSingleObjectRequest;
    }

    public Result<IReadOnlyList<PlacedImage>> Place(string entrySource, SourceObject sourceObject)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);
        ArgumentNullException.ThrowIfNull(sourceObject);

        var linked = _linker.Link(
            new[] { new NamedSourceObject(entrySource, sourceObject) },
            _request);

        return linked.IsSuccess
            ? Result<IReadOnlyList<PlacedImage>>.Success(linked.Value.Images)
            : Result<IReadOnlyList<PlacedImage>>.Failure(linked.Error);
    }
}
