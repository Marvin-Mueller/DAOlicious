using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>What went wrong with an own photo, from the problem code a photo post comes back with.</summary>
public static class PhotoProblem
{
    /// <summary>The message for <paramref name="code"/>; null when it is no photo problem.</summary>
    public static string? Text(Texts t, string? code)
    {
        ArgumentNullException.ThrowIfNull(t);
        return code switch
        {
            "leer" => t["Recipe.Media.Problem.Empty"],
            "voll" => t["Recipe.Media.Problem.Full", RecipePhotoStore.MaxPerRecipe],
            "gross" => t["Recipe.Media.Problem.Large"],
            "typ" => t["Recipe.Media.Problem.Type"],
            "speicher" => t["Recipe.Media.Problem.Storage"],
            _ => null,
        };
    }
}
