namespace OhmKitten.Common.Domain;

/// <summary>
/// Which scope kind one <see cref="ExpansionFrame"/> records: a named macro
/// expansion or one repeat-block iteration. Both allocate fresh expansion
/// identifiers per occurrence, so both belong to the same ordered chain.
/// </summary>
public enum ExpansionKind
{
    Macro,
    Repeat
}
