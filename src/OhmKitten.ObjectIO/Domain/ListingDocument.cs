namespace OhmKitten.ObjectIO.Domain;

/// <summary>
/// The complete input of one listing: the credits for the header, the pass the
/// rows were finalized in (switch 1 makes the session emit a pass-1 listing in
/// addition to the final one), and the ordered row groups to render.
/// </summary>
public sealed class ListingDocument
{
    private readonly ListingLine[] _lines;

    public ListingDocument(string credits, int pass, IEnumerable<ListingLine> lines)
    {
        if (string.IsNullOrWhiteSpace(credits))
        {
            throw new ArgumentException("A listing document requires non-empty credits for its header.", nameof(credits));
        }

        if (pass is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(pass), "A listing pass is 1 or 2.");
        }

        ArgumentNullException.ThrowIfNull(lines);

        var copy = lines.ToArray();
        if (copy.Any(line => line is null))
        {
            throw new ArgumentException("A listing document must not contain null lines.", nameof(lines));
        }

        Credits = credits;
        Pass = pass;
        _lines = copy;
    }

    public string Credits { get; }

    public int Pass { get; }

    public IReadOnlyList<ListingLine> Lines => _lines;
}
