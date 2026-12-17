using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>One assembled line captured for listing output (pass 1 or pass 2).</summary>
public sealed class SessionListingRow
{
    private readonly byte[] _bytes;

    public SessionListingRow(
        string sourceName,
        int lineNumber,
        string sourceText,
        LineProvenance provenance,
        Address? address = null,
        ReadOnlySpan<byte> bytes = default,
        bool isExpanded = false)
    {
        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("A source name is required.", nameof(sourceName));
        }

        if (lineNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lineNumber), "Line numbers are 1-based.");
        }

        ArgumentNullException.ThrowIfNull(sourceText);
        ArgumentNullException.ThrowIfNull(provenance);
        if (!provenance.IsValid)
        {
            throw new ArgumentException("A valid provenance chain is required.", nameof(provenance));
        }

        SourceName = sourceName;
        LineNumber = lineNumber;
        SourceText = sourceText;
        Provenance = provenance;
        Address = address;
        _bytes = bytes.Length == 0 ? Array.Empty<byte>() : bytes.ToArray();
        IsExpanded = isExpanded;
    }

    public string SourceName { get; }

    public int LineNumber { get; }

    public string SourceText { get; }

    public LineProvenance Provenance { get; }

    public Address? Address { get; }

    public ReadOnlyMemory<byte> Bytes => _bytes;

    public bool IsExpanded { get; }
}
