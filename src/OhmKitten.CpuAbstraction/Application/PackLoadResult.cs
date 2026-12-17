using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>Outcome of resolving one pack: the resolved pack plus load diagnostics. A null pack means resolution failed; diagnostics explain why.</summary>
public sealed class PackLoadResult
{
    private readonly Diagnostic[] _diagnostics;

    public PackLoadResult(ResolvedCpuPack? resolved, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);

        Resolved = resolved;
        _diagnostics = CopyOf(diagnostics);
    }

    public ResolvedCpuPack? Resolved { get; }

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public bool Success => Resolved is not null;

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
