namespace OhmKitten.AssemblerCore.Domain;

/// <summary>The value of a symbol exported by a source object.</summary>
public abstract record SymbolValue
{
    private protected SymbolValue()
    {
    }

    public sealed record Absolute : SymbolValue
    {
        public Absolute(long value) => Value = value;

        public long Value { get; }
    }

    public sealed record InSegment : SymbolValue
    {
        public InSegment(SegmentPosition position)
        {
            if (!position.IsValid)
            {
                throw new ArgumentException("A valid segment position is required.", nameof(position));
            }

            Position = position;
        }

        public SegmentPosition Position { get; }
    }
}
