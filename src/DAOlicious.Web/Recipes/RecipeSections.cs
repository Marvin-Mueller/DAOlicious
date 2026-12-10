namespace DAOlicious.Web.Recipes;

/// <summary>
/// Anchors of the recipe page's sections, shared by the sections and the jump bar that leads
/// to them (wish 49e, <c>RecipeSectionDock</c>). Stable German words: they show in the address bar.
/// </summary>
public static class RecipeSections
{
    /// <summary>The verdict panel with the "why?" rows.</summary>
    public const string Verdict = SubstitutePicking.Anchor;

    /// <summary>The ingredient list.</summary>
    public const string Ingredients = "zutaten";

    /// <summary>The steps.</summary>
    public const string Steps = "zubereitung";
}
