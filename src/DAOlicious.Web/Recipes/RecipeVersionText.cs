using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>Loads the text a <see cref="RecipeVersion"/> stands for.</summary>
public static class RecipeVersionText
{
    /// <summary>
    /// The recipe's text for <paramref name="raw"/>: the original for <see cref="RecipeVersion.Original"/>, else the
    /// household's base text. Unevaluated, like <see cref="IRecipeQuery.GetById"/>.
    /// </summary>
    public static RecipeDetail? Load(IRecipeQuery query, string id, ContentLanguage? language, string? raw)
    {
        ArgumentNullException.ThrowIfNull(query);
        return RecipeVersion.Normalize(raw) == RecipeVersion.Original ? query.GetOriginal(id, language) : query.GetById(id, language);
    }
}
