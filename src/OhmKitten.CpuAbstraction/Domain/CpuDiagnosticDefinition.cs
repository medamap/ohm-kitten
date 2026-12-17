namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One CPU-specific diagnostic a pack adds (E8, the data form of design v1.0 §4.1 ICpuDiagnostics): a code plus its message. Template placeholders are not defined here.</summary>
public sealed class CpuDiagnosticDefinition : IEquatable<CpuDiagnosticDefinition>
{
    private readonly string? _code;
    private readonly string? _message;

    public CpuDiagnosticDefinition(string code, string message)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(message);

        _code = code;
        _message = message;
    }

    public string Code => _code ?? string.Empty;

    public string Message => _message ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_code) && !string.IsNullOrWhiteSpace(_message);

    public bool Equals(CpuDiagnosticDefinition? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_code, other._code, StringComparison.Ordinal)
            && string.Equals(_message, other._message, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is CpuDiagnosticDefinition other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_code, _message);

    public static bool operator ==(CpuDiagnosticDefinition? left, CpuDiagnosticDefinition? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuDiagnosticDefinition? left, CpuDiagnosticDefinition? right) => !(left == right);
}
