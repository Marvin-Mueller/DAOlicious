using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>Words around the recipe list that the page and its sheets share.</summary>
public static class RecipeListText
{
    /// <summary>Name of an order.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="sort">The order.</param>
    public static string Sort(Texts t, RecipeSort sort)
    {
        ArgumentNullException.ThrowIfNull(t);
        return sort switch
        {
            RecipeSort.Title => t["Home.Sort.Title"],
            RecipeSort.Time => t["Home.Sort.Time"],
            RecipeSort.Newest => t["Home.Sort.Newest"],
            RecipeSort.Stars => t["Home.Sort.Stars"],
            RecipeSort.Season => t["Home.Sort.Season"],
            RecipeSort.Fit or _ => t["Home.Sort.Fit"],
        };
    }

    /// <summary>The filter sheet's button: how many recipes it will show.</summary>
    /// <param name="t">Texts in the reader's language.</param>
    /// <param name="counts">The sheet's counts.</param>
    public static string Apply(Texts t, RecipeFilterCounts counts)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(counts);
        return counts switch
        {
            { Options.Count: 0 } => t["Home.Filter.Apply"],
            { Total: 0 } => t["Home.Filter.ShowNone"],
            _ => t.Plural("Home.Filter.ShowCount", counts.Total),
        };
    }
}
