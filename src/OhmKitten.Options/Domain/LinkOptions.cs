using OhmKitten.Common.Domain;

namespace OhmKitten.Options.Domain;

/// <summary>Immutable link-mode, source-order, and entry-point configuration.</summary>
public sealed class LinkOptions : IEquatable<LinkOptions>
{
    private readonly IReadOnlyList<string> _concatenationOrder;
    private readonly IReadOnlyList<NamespacePlacement> _placements = Array.Empty<NamespacePlacement>();

    public IReadOnlyList<NamespacePlacement> NamespacePlacements
    {
        get => _placements;
        init => _placements = NamespacePlacement.Snapshot(value);
    }

    public bool ForceTraditional { get; init; }

    public LinkOptions(
        LinkMode mode,
        string? firstSourceName = null,
        IEnumerable<string>? concatenationOrder = null,
        string? entryLabel = null,
        Address? entryAddress = null)
    {
        if (!Enum.IsDefined(typeof(LinkMode), mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown link mode.");
        }

        Mode = mode;
        FirstSourceName = ValidateOptionalName(firstSourceName, nameof(firstSourceName));
        EntryLabel = ValidateOptionalName(entryLabel, nameof(entryLabel));
        EntryAddress = entryAddress;

        var order = concatenationOrder?.Select((name, index) => ValidateRequiredName(name, $"{nameof(concatenationOrder)}[{index}]")).ToArray()
            ?? Array.Empty<string>();
        _concatenationOrder = Array.AsReadOnly(order);

        if (Mode == LinkMode.SingleOrgBase && FirstSourceName is null)
        {
            throw new ArgumentException("Link mode b requires a first source.", nameof(firstSourceName));
        }

        var hasEntryLabel = EntryLabel is not null;
        var hasEntryAddress = EntryAddress.HasValue;
        if (Mode == LinkMode.IgnoreAllOrg && hasEntryLabel == hasEntryAddress)
        {
            throw new ArgumentException("Link mode d requires exactly one of an entry label or address.", nameof(entryLabel));
        }
    }

    public LinkMode Mode { get; }

    public string? FirstSourceName { get; }

    public IReadOnlyList<string> ConcatenationOrder => _concatenationOrder;

    public string? EntryLabel { get; }

    public Address? EntryAddress { get; }

    public bool Equals(LinkOptions? other) =>
        other is not null
        && NamespacePlacements.SequenceEqual(other.NamespacePlacements)
        && ForceTraditional == other.ForceTraditional
        && Mode == other.Mode
        && string.Equals(FirstSourceName, other.FirstSourceName, StringComparison.Ordinal)
        && string.Equals(EntryLabel, other.EntryLabel, StringComparison.Ordinal)
        && Nullable.Equals(EntryAddress, other.EntryAddress)
        && _concatenationOrder.SequenceEqual(other._concatenationOrder, StringComparer.Ordinal);

    public override bool Equals(object? obj) => obj is LinkOptions other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Mode);
        hash.Add(ForceTraditional);
        foreach (var placement in NamespacePlacements)
        {
            hash.Add(placement);
        }

        hash.Add(FirstSourceName, StringComparer.Ordinal);
        hash.Add(EntryLabel, StringComparer.Ordinal);
        hash.Add(EntryAddress);

        foreach (var sourceName in _concatenationOrder)
        {
            hash.Add(sourceName, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(LinkOptions? left, LinkOptions? right) => Equals(left, right);

    public static bool operator !=(LinkOptions? left, LinkOptions? right) => !Equals(left, right);

    private static string? ValidateOptionalName(string? value, string parameterName)
    {
        if (value is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A provided name must not be empty.", parameterName);
        }

        return value;
    }

    private static string ValidateRequiredName(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A source name must not be empty.", parameterName);
        }

        return value;
    }
}
