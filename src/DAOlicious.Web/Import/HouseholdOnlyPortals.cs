using DAOlicious.Web.Household;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>
/// The portals whose terms leave only private use open (ADR 0094): searched and shown as long as
/// household one is the only one. A second household switches them off at once, without anybody
/// having to think of it. The agent's demo household does not count, it never sees finds.
/// </summary>
public sealed class HouseholdOnlyPortals(IOptions<RecipeImportOptions> options, HouseholdRegistry households)
{
    private bool OneHousehold => households.Index is not { } index || index.All().Count == 0;

    /// <summary>What the search may read on top of the portals that are open to everyone.</summary>
    public IReadOnlyList<string> Readable => OneHousehold ? options.Value.HouseholdOnlyPortals : [];

    /// <summary>Whether a find of <paramref name="portal"/> may be shown.</summary>
    public bool MayShow(string portal) =>
        OneHousehold || !options.Value.HouseholdOnlyPortals.Contains(portal, StringComparer.Ordinal);
}
