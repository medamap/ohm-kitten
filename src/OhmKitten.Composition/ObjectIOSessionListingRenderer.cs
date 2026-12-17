using OhmKitten.AssemblerCore.Application;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Adapter connecting <see cref="AssemblySession"/>'s listing port to
/// ObjectIO's <see cref="IListingFormatter"/> (OHM-0026 handoff).
/// </summary>
internal sealed class ObjectIOSessionListingRenderer : ISessionListingRenderer
{
    private readonly IListingFormatter _formatter;

    public ObjectIOSessionListingRenderer(IListingFormatter formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        _formatter = formatter;
    }

    public string Render(
        string credits,
        int passNumber,
        IReadOnlyList<SessionListingRow> rows,
        bool listAddressesWithoutObject,
        bool expandTabsInListing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(credits);
        ArgumentNullException.ThrowIfNull(rows);

        var lines = new List<ListingLine>(rows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            lines.Add(new ListingLine(
                row.SourceName,
                row.LineNumber,
                row.SourceText,
                row.Address,
                row.Bytes.Span,
                row.Provenance));
        }

        var document = new ListingDocument(credits, passNumber, lines);
        var options = new ListingOptions
        {
            ListAddressesWithoutObject = listAddressesWithoutObject,
            ExpandTabsInListing = expandTabsInListing
        };

        return _formatter.Format(document, options);
    }
}
