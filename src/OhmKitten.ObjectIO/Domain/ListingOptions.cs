namespace OhmKitten.ObjectIO.Domain;

/// <summary>
/// Resolved listing values. The session resolves these from the API overrides,
/// source-level $SW changes, and defaults; ObjectIO only renders them, so this
/// type deliberately mirrors the A/T switch names without referencing Options.
/// </summary>
public sealed record ListingOptions
{
    private int _tabWidth = 8;

    /// <summary>Switch A: show addresses for rows without object bytes.</summary>
    public bool ListAddressesWithoutObject { get; init; }

    /// <summary>Switch T: expand tab characters in source text to spaces.</summary>
    public bool ExpandTabsInListing { get; init; }

    /// <summary>Tab stop width used when <see cref="ExpandTabsInListing"/> is set; defaults to 8.</summary>
    public int TabWidth
    {
        get => _tabWidth;
        init => _tabWidth = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Tab width must be positive.");
    }
}
