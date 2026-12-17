using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>Outputs produced by one pass of <see cref="ISessionPassEngine"/>.</summary>
public sealed class SessionPassExecutionResult
{
    private readonly SessionListingRow[] _listingRows;

    public SessionPassExecutionResult(
        ISessionPassState passState,
        IReadOnlyList<SessionListingRow>? listingRows = null,
        SourceObject? sourceObject = null)
    {
        ArgumentNullException.ThrowIfNull(passState);

        PassState = passState;
        _listingRows = listingRows is null ? Array.Empty<SessionListingRow>() : CopyRows(listingRows);
        SourceObject = sourceObject;
    }

    public ISessionPassState PassState { get; }

    public IReadOnlyList<SessionListingRow> ListingRows => _listingRows;

    /// <summary>Finalized source object emitted by pass 2; null on pass 1 or when assembly failed before object emission.</summary>
    public SourceObject? SourceObject { get; }

    private static SessionListingRow[] CopyRows(IReadOnlyList<SessionListingRow> rows)
    {
        var copy = new SessionListingRow[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            copy[i] = rows[i] ?? throw new ArgumentException("Listing rows must not contain null entries.", nameof(rows));
        }

        return copy;
    }
}
