namespace DAOlicious.Web.Recipes;

/// <summary>
/// The cooking page's address for coming back to one screen after a form post (js/cook-here.js),
/// with the language and version the person cooked.
/// </summary>
public static class CookingAddress
{
    /// <summary>
    /// <c>/recipe/{id}/cook?…#schritt-{screen}</c>: <c>original=1</c> for the original
    /// language, <c>fassung=original|unsere</c> for a text as written (<see cref="RecipeVersion"/>), plus any
    /// <paramref name="extra"/> query pairs that have a value (escaped here).
    /// </summary>
    public static string For(string recipeId, string? original, string? version, int screen, params (string Key, string? Value)[] extra)
    {
        var query = new List<string>();
        if (original == "1")
        {
            query.Add("original=1");
        }

        if (RecipeVersion.Normalize(version) is { } shown)
        {
            query.Add($"{Components.UI.RecipeAdaptSwitch.Param}={shown}");
        }

        query.AddRange(extra.Where(e => !string.IsNullOrEmpty(e.Value)).Select(e => $"{e.Key}={Uri.EscapeDataString(e.Value!)}"));

        var tail = query.Count == 0 ? "" : "?" + string.Join('&', query);
        return $"/recipe/{Uri.EscapeDataString(recipeId)}/cook{tail}#schritt-{Math.Max(screen, 0)}";
    }
}
