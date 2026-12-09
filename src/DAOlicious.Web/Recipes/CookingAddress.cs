namespace DAOlicious.Web.Recipes;

/// <summary>
/// The cooking page's address for coming back to one screen after a form post (js/cook-here.js),
/// with the language and version the person cooked.
/// </summary>
public static class CookingAddress
{
    /// <summary>
    /// <c>/recipe/{id}/kochen?…#schritt-{screen}</c>: <c>original=1</c> for the original
    /// language, <c>fassung=original</c> for the recipe as written, plus one optional
    /// <paramref name="extra"/> query pair (the value is escaped).
    /// </summary>
    public static string For(string recipeId, string? original, string? version, int screen, (string Key, string Value)? extra = null)
    {
        var query = new List<string>();
        if (original == "1")
        {
            query.Add("original=1");
        }

        if (version == "original")
        {
            query.Add($"{Components.UI.RecipeAdaptSwitch.Param}=original");
        }

        if (extra is var (key, value))
        {
            query.Add($"{key}={Uri.EscapeDataString(value)}");
        }

        var tail = query.Count == 0 ? "" : "?" + string.Join('&', query);
        return $"/recipe/{Uri.EscapeDataString(recipeId)}/kochen{tail}#schritt-{Math.Max(screen, 0)}";
    }
}
