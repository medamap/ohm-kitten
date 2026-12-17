using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Domain;

/// <summary>Maps one emitted byte position to its source location.</summary>
public sealed class SourceMapEntry
{
    public SourceMapEntry(SegmentPosition position, SourceLocation sourceLocation)
    {
        if (!position.IsValid)
        {
            throw new ArgumentException("A valid segment position is required.", nameof(position));
        }

        if (!sourceLocation.IsValid)
        {
            throw new ArgumentException("A valid source location is required.", nameof(sourceLocation));
        }

        Position = position;
        SourceLocation = sourceLocation;
    }

    public SegmentPosition Position { get; }

    public SourceLocation SourceLocation { get; }
}
