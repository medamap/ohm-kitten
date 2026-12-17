namespace OhmKitten.Common.Domain;

/// <summary>A stable, structured failure used by synchronous Result values.</summary>
public readonly struct Error : IEquatable<Error>
{
    private readonly string? _code;
    private readonly string? _message;

    public Error(string code, string message)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("An error code must not be empty.", nameof(code));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("An error message must not be empty.", nameof(message));
        }

        _code = code;
        _message = message;
    }

    public string Code => _code ?? string.Empty;

    public string Message => _message ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_code) && !string.IsNullOrWhiteSpace(_message);

    public bool Equals(Error other) =>
        string.Equals(_code, other._code, StringComparison.Ordinal)
        && string.Equals(_message, other._message, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is Error other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_code, _message);

    public static bool operator ==(Error left, Error right) => left.Equals(right);

    public static bool operator !=(Error left, Error right) => !left.Equals(right);
}
