namespace DAOlicious.Web.Components.UI;

/// <summary>What stands in a recipe's picture frame while it has no picture.</summary>
public static class RecipeInitial
{
    /// <summary>The title's first letter, a dot when it has none.</summary>
    /// <param name="title">The recipe's title.</param>
    public static string Of(string title) =>
        title.FirstOrDefault(char.IsLetter) is var c and not '\0' ? char.ToUpperInvariant(c).ToString() : "·";
}
