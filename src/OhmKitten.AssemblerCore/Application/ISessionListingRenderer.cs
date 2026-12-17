namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Port used by <see cref="AssemblySession"/> to format pass-1 and pass-2
/// listings without coupling AssemblerCore to ObjectIO internals.
/// </summary>
public interface ISessionListingRenderer
{
    /// <summary>Renders one pass's listing rows using resolved A/T switches.</summary>
    string Render(
        string credits,
        int passNumber,
        IReadOnlyList<SessionListingRow> rows,
        bool listAddressesWithoutObject,
        bool expandTabsInListing);
}
