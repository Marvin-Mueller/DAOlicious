using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>
/// The portals whose terms leave only private use open (ADR 0094): searched and shown when the
/// installation names them, for every household. Naming one is a promise that only people known to
/// the operator use the app; nothing here can check that.
/// </summary>
public sealed class PrivatePortals(IOptions<RecipeImportOptions> options)
{
    /// <summary>
    /// The portals whose finds everyone may see. The others are named by the installation; one that
    /// is on neither list stays hidden, so taking a portal out of the configuration never opens it.
    /// </summary>
    private static readonly string[] OpenToEveryone = ["Fooby"];

    /// <summary>What the search may read on top of the portals that are open to everyone.</summary>
    public IReadOnlyList<string> Readable => options.Value.PrivatePortals;

    /// <summary>Whether a find of <paramref name="portal"/> may be shown.</summary>
    public bool MayShow(string portal) =>
        OpenToEveryone.Contains(portal, StringComparer.Ordinal) || Readable.Contains(portal, StringComparer.Ordinal);
}
