using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.ObjectIO.Domain;

/// <summary>
/// One listing row group: a source line identity plus its finalized address,
/// attributed bytes, and provenance chain. Source lines and emitted bytes are
/// deliberately not one-to-one: bytes may be empty (comments, directives) or
/// span several rows (macros, structured lowering, synthesized sequences), and
/// the address is carried independently so switch A can show it without bytes.
/// </summary>
public sealed class ListingLine
{
    private readonly byte[] _bytes;

    public ListingLine(
        string sourceName,
        int lineNumber,
        string text,
        Address? address,
        ReadOnlySpan<byte> bytes,
        LineProvenance provenance)
    {
        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("A listing line requires a non-empty source name.", nameof(sourceName));
        }

        if (lineNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lineNumber), "Listing line numbers are one-based.");
        }

        ArgumentNullException.ThrowIfNull(text);

        if (text.Contains('\n'))
        {
            throw new ArgumentException("A listing line holds a single source line and must not contain line feeds.", nameof(text));
        }

        ArgumentNullException.ThrowIfNull(provenance);

        if (!provenance.IsValid)
        {
            throw new ArgumentException("A listing line requires a valid provenance chain.", nameof(provenance));
        }

        if (address.HasValue && (long)address.Value.Value + bytes.Length > PlacedImage.MaximumAddressSpaceSize)
        {
            throw new ArgumentException("The attributed bytes extend beyond the Z80 address space.", nameof(bytes));
        }

        SourceName = sourceName;
        LineNumber = lineNumber;
        Text = text;
        Address = address;
        _bytes = bytes.ToArray();
        Provenance = provenance;
    }

    public string SourceName { get; }

    public int LineNumber { get; }

    public string Text { get; }

    public Address? Address { get; }

    public ReadOnlyMemory<byte> Bytes => _bytes;

    public LineProvenance Provenance { get; }
}
