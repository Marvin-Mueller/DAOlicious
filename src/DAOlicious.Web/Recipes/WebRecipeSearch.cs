using System.Data.Common;
using DAOlicious.Data;
using DAOlicious.Web.Import;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "From the web" below a searched dish (ADR 0094): recipes of the portals whose name matches and
/// that the household does not have. Compares stored names only: no request, and nothing is said
/// about who can eat them, because nobody has read them yet. Off with the nightly search: names stored
/// earlier then stay unused, and no browser asks the portal for a picture.
/// </summary>
public sealed partial class WebRecipeSearch(
    IWebRecipes web, IRecipeQuery recipes, RecipeExtrasStore extras, IOptions<RecipeImportOptions> options, ILogger<WebRecipeSearch> logger)
{
    /// <summary>A few to choose from, not a second search engine.</summary>
    internal const int Shown = 5;

    /// <summary>Shorter words fit half the portal.</summary>
    internal const int MinQueryLength = 3;

    /// <summary>From this length a word may be written apart in the name ("Kürbislasagne", "Kürbis Lasagne").</summary>
    private const int MinJoinedLength = 8;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the names of recipes from the web failed")]
    private static partial void LogUnreadable(ILogger logger, Exception exception);

    /// <summary>The best matches for what was typed; empty when there is none or they cannot be read.</summary>
    public IReadOnlyList<WebRecipe> For(string? query)
    {
        if (!options.Value.DiscoverRecipes || query is null || query.Trim().Length < MinQueryLength)
        {
            return [];
        }

        try
        {
            // Typos need a look at every name, so only a search that nothing else answers pays for that.
            var hits = Matching(web.Holding(RecipeSearch.Parse(query).Words), query);
            // What lies in the trash is hidden on the household's list, so here it may come back.
            var deleted = extras.DeletedIds();
            return [.. (hits.Count > 0 ? hits : Matching(web.All(), query))
                .Where(r => deleted.Contains(r.Id) || recipes.GetById(r.Id) is null).Take(Shown)];
        }
        catch (DbException ex)
        {
            LogUnreadable(logger, ex);
            return [];
        }
    }

    /// <summary>The page of the recipe with <paramref name="id"/>; null for an id that is not stored, or when the search is off.</summary>
    public string? AddressOf(string? id)
    {
        try
        {
            return id is null || !options.Value.DiscoverRecipes ? null : web.Find(id)?.SourceUrl;
        }
        catch (DbException ex)
        {
            LogUnreadable(logger, ex);
            return null;
        }
    }

    /// <summary>
    /// Best match first; among equals the name that starts with the search, then the shortest:
    /// the plain dish before its variations. Names that only resemble the word stay away as soon as one has it.
    /// </summary>
    internal static List<WebRecipe> Matching(IReadOnlyList<WebRecipe> all, string query)
    {
        var search = RecipeSearch.Parse(query);
        if (search.IsEmpty)
        {
            return [];
        }

        var start = RecipeSearch.Normalize(query).Trim();
        var mayBeApart = search.Words is [{ Length: >= MinJoinedLength }];
        var hits = all
            .Select(r => (Recipe: r, Score: search.Score(r.Title, Spellings(r.Title, mayBeApart))))
            .Where(x => x.Score > 0)
            .ToList();
        var best = hits.Count == 0 ? 0 : hits.Max(x => x.Score);
        return
        [
            .. hits
                .Where(x => x.Score * 2 >= best)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => RecipeSearch.Normalize(x.Recipe.Title).StartsWith(start, StringComparison.Ordinal) ? 0 : 1)
                .ThenBy(x => x.Recipe.Title.Length)
                .ThenBy(x => x.Recipe.Id, StringComparer.Ordinal)
                .Select(x => x.Recipe),
        ];
    }

    /// <summary>Other ways to write the name: in one word, and without the apostrophe ("Zaatar" for "Za'atar").</summary>
    private static IEnumerable<string> Spellings(string title, bool mayBeApart)
    {
        if (mayBeApart)
        {
            yield return title.Replace(" ", "", StringComparison.Ordinal);
        }

        if (title.Contains('\'', StringComparison.Ordinal))
        {
            yield return title.Replace("'", "", StringComparison.Ordinal);
        }
    }
}
