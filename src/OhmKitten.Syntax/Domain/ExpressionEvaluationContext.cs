namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Per-evaluation inputs owned by the caller: the current location counter for
/// <c>$</c>, the optional source line number for <c>$NO</c>, and the symbol
/// resolver for symbol references.
/// </summary>
public readonly struct ExpressionEvaluationContext : IEquatable<ExpressionEvaluationContext>
{
    private readonly ISymbolResolver? _symbolResolver;

    public ExpressionEvaluationContext(uint locationCounter, ISymbolResolver symbolResolver)
        : this(locationCounter, symbolResolver, lineNumber: null)
    {
    }

    public ExpressionEvaluationContext(uint locationCounter, ISymbolResolver symbolResolver, uint? lineNumber)
    {
        ArgumentNullException.ThrowIfNull(symbolResolver);

        LocationCounter = locationCounter;
        LineNumber = lineNumber;
        _symbolResolver = symbolResolver;
    }

    public uint LocationCounter { get; }

    /// <summary>Gets the current source line number supplied for <c>$NO</c>, or null when unavailable.</summary>
    public uint? LineNumber { get; }

    public ISymbolResolver SymbolResolver => _symbolResolver!;

    /// <summary>Returns false for the default struct value, which has no resolver.</summary>
    public bool IsValid => _symbolResolver is not null;

    public bool Equals(ExpressionEvaluationContext other) =>
        LocationCounter == other.LocationCounter
        && LineNumber == other.LineNumber
        && ReferenceEquals(_symbolResolver, other._symbolResolver);

    public override bool Equals(object? obj) => obj is ExpressionEvaluationContext other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(LocationCounter, LineNumber, _symbolResolver);

    public static bool operator ==(ExpressionEvaluationContext left, ExpressionEvaluationContext right) =>
        left.Equals(right);

    public static bool operator !=(ExpressionEvaluationContext left, ExpressionEvaluationContext right) =>
        !left.Equals(right);
}
