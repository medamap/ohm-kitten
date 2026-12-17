namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>What assembling one verification case produced: the emitted bytes plus diagnostic codes in emission order.</summary>
public sealed class CaseAssemblyResult
{
    private readonly byte[] _bytes;
    private readonly string[] _diagnosticCodes;

    public CaseAssemblyResult(IReadOnlyList<byte> bytes, IReadOnlyList<string> diagnosticCodes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(diagnosticCodes);

        _bytes = CopyOf(bytes);
        _diagnosticCodes = CopyOf(diagnosticCodes);
    }

    public IReadOnlyList<byte> Bytes => _bytes;

    public IReadOnlyList<string> DiagnosticCodes => _diagnosticCodes;

    private static byte[] CopyOf(IReadOnlyList<byte> source)
    {
        var copy = new byte[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }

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
