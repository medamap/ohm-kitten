namespace OhmKitten.Common.Domain;

/// <summary>A structured OHM diagnostic identifier, such as OHM-SYN-001.</summary>
public readonly struct DiagnosticCode : IEquatable<DiagnosticCode>
{
    private readonly string? _value;

    private DiagnosticCode(string value)
    {
        _value = value;
    }

    public string Value => _value ?? string.Empty;

    public bool IsValid => IsWellFormed(_value);

    public static bool TryCreate(string? value, out DiagnosticCode code)
    {
        if (!IsWellFormed(value))
        {
            code = default;
            return false;
        }

        code = new DiagnosticCode(value!);
        return true;
    }

    public bool Equals(DiagnosticCode other) =>
        string.Equals(_value, other._value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is DiagnosticCode other && Equals(other);

    public override int GetHashCode() => _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    public override string ToString() => Value;

    public static bool operator ==(DiagnosticCode left, DiagnosticCode right) => left.Equals(right);

    public static bool operator !=(DiagnosticCode left, DiagnosticCode right) => !left.Equals(right);

    private static bool IsWellFormed(string? value)
    {
        if (value is null || value.Length != 11
            || value[0] != 'O' || value[1] != 'H' || value[2] != 'M'
            || value[3] != '-' || value[7] != '-')
        {
            return false;
        }

        for (var index = 4; index <= 6; index++)
        {
            if (value[index] < 'A' || value[index] > 'Z')
            {
                return false;
            }
        }

        for (var index = 8; index <= 10; index++)
        {
            if (value[index] < '0' || value[index] > '9')
            {
                return false;
            }
        }

        return true;
    }
}
