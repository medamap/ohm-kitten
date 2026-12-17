namespace OhmKitten.ObjectIO.Domain;

/// <summary>Renders a listing document to text under resolved listing options.</summary>
public interface IListingFormatter
{
    /// <summary>Formats one listing document deterministically.</summary>
    /// <param name="document">The finalized rows, credits, and pass to render.</param>
    /// <param name="options">The resolved A/T listing values.</param>
    /// <returns>The listing text with one trailing line feed.</returns>
    string Format(ListingDocument document, ListingOptions options);
}
