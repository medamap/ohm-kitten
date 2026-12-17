using OhmKitten.Common.Domain;

namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Outcome of encoding one instruction: the emitted bytes plus diagnostics. Failures carry no bytes; diagnostics explain why.</summary>
public sealed class PackEncodeResult
{
    private readonly byte[] _bytes;
    private readonly Diagnostic[] _diagnostics;

    public PackEncodeResult(IReadOnlyList<byte> bytes, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(diagnostics);

        _bytes = CopyOf(bytes);
        _diagnostics = CopyOf(diagnostics);
    }

    public IReadOnlyList<byte> Bytes => _bytes;

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    private static byte[] CopyOf(IReadOnlyList<byte> source)
    {
        var copy = new byte[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }

    private static Diagnostic[] CopyOf(IReadOnlyList<Diagnostic> source)
    {
        var copy = new Diagnostic[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
