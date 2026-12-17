namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Tracks whether a numeric operand literal's spelling came directly from the
/// source text or was synthesized/derived during lowering or expansion.
/// Default value (<see cref="Derived"/>) is fail-closed: notation-dependent
/// optimizations (E6) fire only for <see cref="SourceLiteral"/>.
/// </summary>
public enum CpuLiteralProvenance
{
    /// <summary>Derived, split, adjusted, or synthesized value (fail-closed: never triggers E6 optimization).</summary>
    Derived = 0,

    /// <summary>Parsed directly from a numeric literal token in the source text.</summary>
    SourceLiteral = 1,
}
