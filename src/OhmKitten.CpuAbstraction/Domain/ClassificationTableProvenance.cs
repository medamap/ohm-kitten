namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Source-table provenance for a single extracted classification cell.
/// </summary>
public readonly record struct ClassificationTableProvenance(
    string TableId,
    int HtmlLine,
    int RowIndex,
    int ColIndex);
