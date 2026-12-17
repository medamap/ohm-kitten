namespace OhmKitten.Common.Domain;

/// <summary>A one-based source position used to locate diagnostics.</summary>
public readonly struct SourceLocation : IEquatable<SourceLocation>
{
    private readonly string? _sourceName;

    public SourceLocation(string sourceName, int line, int column)
    {
        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("A source name must not be empty.", nameof(sourceName));
        }

        if (line < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(line), "Source lines are one-based.");
        }

        if (column < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(column), "Source columns are one-based.");
        }

        _sourceName = sourceName;
        Line = line;
        Column = column;
    }

    public string SourceName => _sourceName ?? string.Empty;

    public int Line { get; }

    public int Column { get; }

    public bool IsValid => !string.IsNullOrWhiteSpace(_sourceName) && Line >= 1 && Column >= 1;

    public bool Equals(SourceLocation other) =>
        string.Equals(_sourceName, other._sourceName, StringComparison.Ordinal)
        && Line == other.Line
        && Column == other.Column;

    public override bool Equals(object? obj) => obj is SourceLocation other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_sourceName, Line, Column);

    public static bool operator ==(SourceLocation left, SourceLocation right) => left.Equals(right);

    public static bool operator !=(SourceLocation left, SourceLocation right) => !left.Equals(right);
}
