namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One pack conformance case (addendum §4, same source-fragment to expected-bytes-or-diagnostics shape as the refinements §D corpus): an identifier, a source fragment, a byte expectation, and expected diagnostic codes in emission order.</summary>
public sealed class PackConformanceCase : IEquatable<PackConformanceCase>
{
    private readonly string? _caseId;
    private readonly string? _sourceFragment;
    private readonly string[] _expectedDiagnosticCodes;

    public PackConformanceCase(
        string caseId,
        string sourceFragment,
        PackBytesExpectation expectedBytes,
        IReadOnlyList<string> expectedDiagnosticCodes)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        ArgumentNullException.ThrowIfNull(sourceFragment);
        ArgumentNullException.ThrowIfNull(expectedBytes);
        ArgumentNullException.ThrowIfNull(expectedDiagnosticCodes);

        _caseId = caseId;
        _sourceFragment = sourceFragment;
        ExpectedBytes = expectedBytes;
        _expectedDiagnosticCodes = CopyOf(expectedDiagnosticCodes);
    }

    public string CaseId => _caseId ?? string.Empty;

    public string SourceFragment => _sourceFragment ?? string.Empty;

    public PackBytesExpectation ExpectedBytes { get; }

    public IReadOnlyList<string> ExpectedDiagnosticCodes => _expectedDiagnosticCodes;

    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_caseId)
                || string.IsNullOrWhiteSpace(_sourceFragment)
                || !ExpectedBytes.IsValid)
            {
                return false;
            }

            for (var index = 0; index < _expectedDiagnosticCodes.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(_expectedDiagnosticCodes[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(PackConformanceCase? other)
    {
        if (other is null
            || !string.Equals(_caseId, other._caseId, StringComparison.Ordinal)
            || !string.Equals(_sourceFragment, other._sourceFragment, StringComparison.Ordinal)
            || !ExpectedBytes.Equals(other.ExpectedBytes)
            || _expectedDiagnosticCodes.Length != other._expectedDiagnosticCodes.Length)
        {
            return false;
        }

        for (var index = 0; index < _expectedDiagnosticCodes.Length; index++)
        {
            if (!string.Equals(_expectedDiagnosticCodes[index], other._expectedDiagnosticCodes[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is PackConformanceCase other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_caseId);
        hash.Add(_sourceFragment);
        hash.Add(ExpectedBytes);
        for (var index = 0; index < _expectedDiagnosticCodes.Length; index++)
        {
            hash.Add(_expectedDiagnosticCodes[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(PackConformanceCase? left, PackConformanceCase? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(PackConformanceCase? left, PackConformanceCase? right) => !(left == right);

    private static string[] CopyOf(IReadOnlyList<string> source)
    {
        var copy = new string[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
