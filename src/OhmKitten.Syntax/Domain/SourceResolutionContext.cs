namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Where one $INCLUDE/$CHAIN stands in the source supply walk, passed as a
/// plain value so the resolver stays stateless (design §2.2: the session owns
/// current state and hands values to the responsibility). Depth counts $INCLUDE
/// steps from the entry source: the entry source is depth zero, each nested
/// include adds one, and $CHAIN never nests (it names the next source to read).
/// </summary>
public readonly struct SourceResolutionContext : IEquatable<SourceResolutionContext>
{
    /// <summary>Creates a resolution context at one nesting depth.</summary>
    /// <param name="depth">
    /// The $INCLUDE steps from the entry source; must not be negative.
    /// </param>
    public SourceResolutionContext(int depth)
    {
        if (depth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(depth), "Resolution depth counts from the entry source.");
        }

        Depth = depth;
    }

    /// <summary>The $INCLUDE steps from the entry source.</summary>
    public int Depth { get; }

    public bool Equals(SourceResolutionContext other) => Depth == other.Depth;

    public override bool Equals(object? obj) => obj is SourceResolutionContext other && Equals(other);

    public override int GetHashCode() => Depth.GetHashCode();

    public static bool operator ==(SourceResolutionContext left, SourceResolutionContext right) => left.Equals(right);

    public static bool operator !=(SourceResolutionContext left, SourceResolutionContext right) => !left.Equals(right);
}
