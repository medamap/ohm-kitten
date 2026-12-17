namespace OhmKitten.AssemblerCore.Domain;

/// <summary>A zero-based byte position within a source-object segment.</summary>
public readonly struct SegmentPosition : IEquatable<SegmentPosition>
{
    public SegmentPosition(SegmentId segmentId, int offset)
    {
        if (!segmentId.IsValid)
        {
            throw new ArgumentException("A valid segment identifier is required.", nameof(segmentId));
        }

        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "A segment offset must not be negative.");
        }

        SegmentId = segmentId;
        Offset = offset;
    }

    public SegmentId SegmentId { get; }

    public int Offset { get; }

    public bool IsValid => SegmentId.IsValid && Offset >= 0;

    public bool Equals(SegmentPosition other) => SegmentId == other.SegmentId && Offset == other.Offset;

    public override bool Equals(object? obj) => obj is SegmentPosition other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(SegmentId, Offset);

    public static bool operator ==(SegmentPosition left, SegmentPosition right) => left.Equals(right);

    public static bool operator !=(SegmentPosition left, SegmentPosition right) => !left.Equals(right);
}
