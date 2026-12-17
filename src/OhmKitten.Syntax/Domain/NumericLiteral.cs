namespace OhmKitten.Syntax.Domain;

/// <summary>A numeric literal's unsigned value paired with its exact source token.</summary>
public readonly record struct NumericLiteral
{
    private readonly string? _originalText;

    public NumericLiteral(uint value, string originalText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalText);

        Value = value;
        _originalText = originalText;
    }

    public uint Value { get; }

    /// <summary>Gets the source token without normalizing its radix, digits, prefix, suffix, or casing.</summary>
    public string OriginalText => _originalText ?? string.Empty;

    /// <summary>Returns false for the default struct value, which has no source spelling.</summary>
    public bool IsValid => _originalText is not null;
}
