namespace OhmKitten.AssemblerCore.Domain;

/// <summary>A symbol definition exported from a source object.</summary>
public sealed class PublicSymbol
{
    public PublicSymbol(string name, SymbolValue value)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A public symbol name must not be empty.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(value);

        Name = name;
        Value = value;
    }

    public string Name { get; }

    public SymbolValue Value { get; }
}
