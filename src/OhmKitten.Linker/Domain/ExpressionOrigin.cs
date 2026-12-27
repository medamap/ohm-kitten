using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.Linker.Domain;

/// <summary>Segment coordinates retained separately from the final numeric value.</summary>
public readonly record struct ExpressionOrigin(Segment? Segment, long Offset, bool CrossSegment = false);
