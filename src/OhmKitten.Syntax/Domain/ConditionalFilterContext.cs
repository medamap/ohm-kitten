namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Per-run inputs for conditional-assembly filtering: which assembly pass the
/// session is preprocessing ($IF1 holds in pass one, $IF2 in pass two), the
/// current location counter for the current-location term, and the symbol
/// resolver for symbol terms. The filter only sees this port and never touches
/// a concrete symbol table; the session adapter supplies the implementation.
/// </summary>
public readonly struct ConditionalFilterContext : IEquatable<ConditionalFilterContext>
{
    private readonly ISymbolResolver? _symbolResolver;

    public ConditionalFilterContext(int pass, uint locationCounter, ISymbolResolver symbolResolver)
    {
        if (pass != 1 && pass != 2)
        {
            throw new ArgumentOutOfRangeException(nameof(pass), "Conditional assembly runs for pass one or pass two.");
        }

        ArgumentNullException.ThrowIfNull(symbolResolver);

        Pass = pass;
        LocationCounter = locationCounter;
        _symbolResolver = symbolResolver;
    }

    /// <summary>Gets the assembly pass being preprocessed: 1 or 2.</summary>
    public int Pass { get; }

    public uint LocationCounter { get; }

    public ISymbolResolver SymbolResolver => _symbolResolver!;

    /// <summary>Returns false for the default struct value, which names no pass and no resolver.</summary>
    public bool IsValid => (Pass == 1 || Pass == 2) && _symbolResolver is not null;

    public bool Equals(ConditionalFilterContext other) =>
        Pass == other.Pass
        && LocationCounter == other.LocationCounter
        && ReferenceEquals(_symbolResolver, other._symbolResolver);

    public override bool Equals(object? obj) => obj is ConditionalFilterContext other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Pass, LocationCounter, _symbolResolver);

    public static bool operator ==(ConditionalFilterContext left, ConditionalFilterContext right) =>
        left.Equals(right);

    public static bool operator !=(ConditionalFilterContext left, ConditionalFilterContext right) =>
        !left.Equals(right);
}
