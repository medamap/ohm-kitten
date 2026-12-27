namespace OhmKitten.Common.Domain;

/// <summary>A structured assembler diagnostic with an optional source position.</summary>
public readonly struct Diagnostic : IEquatable<Diagnostic>
{
    private readonly string? _message;

    public Diagnostic(DiagnosticCode code, SourceLocation? location, string message, bool isWarning = false)
    {
        if (!code.IsValid)
        {
            throw new ArgumentException("A diagnostic code must be valid.", nameof(code));
        }

        if (location is { } sourceLocation && !sourceLocation.IsValid)
        {
            throw new ArgumentException("A source location must be valid when supplied.", nameof(location));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A diagnostic message must not be empty.", nameof(message));
        }

        IsWarning = isWarning;
        Code = code;
        Location = location;
        _message = message;
    }

    public bool IsWarning { get; }

    public DiagnosticCode Code { get; }

    public SourceLocation? Location { get; }

    public string Message => _message ?? string.Empty;

    public bool IsValid => Code.IsValid && (!Location.HasValue || Location.Value.IsValid) && !string.IsNullOrWhiteSpace(_message);

    public bool Equals(Diagnostic other) =>
        IsWarning == other.IsWarning
        && Code.Equals(other.Code)
        && Nullable.Equals(Location, other.Location)
        && string.Equals(_message, other._message, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is Diagnostic other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Code, Location, _message, IsWarning);

    public static bool operator ==(Diagnostic left, Diagnostic right) => left.Equals(right);

    public static bool operator !=(Diagnostic left, Diagnostic right) => !left.Equals(right);
}
