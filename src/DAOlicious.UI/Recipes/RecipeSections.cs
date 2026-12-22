namespace DAOlicious.Web.Recipes;

/// <summary>
/// Anchors of the recipe page's sections, shared by the sections and the links that lead to
/// them. Stable German words: they show in the address bar.
/// </summary>
public static class RecipeSections
{
    /// <summary>The verdict panel with the "why?" rows.</summary>
    public const string Verdict = "warum";

    /// <summary>The ingredient list.</summary>
    public const string Ingredients = "zutaten";

    /// <summary>The steps.</summary>
    public const string Steps = "zubereitung";

    /// <summary>The viewer for the household's own photos, which the hero and the steps' marks open. Only the web has it.</summary>
    public const string PhotoViewer = "photo-viewer";
}
