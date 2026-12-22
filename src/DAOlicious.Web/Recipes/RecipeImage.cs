using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Which picture stands for a recipe in the list, the shelves and the recipe page
/// (docs/features/own-photos.md): the own photo chosen as the recipe's picture, else the
/// source's picture, else the first own photo. A plain read of stored data (ADR 0001).
/// </summary>
public static class RecipeImage
{
    /// <summary>Web path of an own photo.</summary>
    public static string PhotoPath(string name) => RecipePhotoPaths.Own + name;

    /// <summary>The own photo shown as the recipe's picture; null when the source's picture (or none) shows.</summary>
    public static string? OwnShown(string? sourcePath, RecipeExtras? extras)
    {
        var photos = extras?.Photos ?? [];
        return (extras?.Cover, string.IsNullOrWhiteSpace(sourcePath)) switch
        {
            ({ } cover, _) when photos.Contains(cover, StringComparer.Ordinal) => cover,
            (_, true) when photos.Count > 0 => photos[0],
            _ => null,
        };
    }

    /// <summary>Web path of the picture that stands for the recipe; null when there is none.</summary>
    public static string? For(string? sourcePath, RecipeExtras? extras) =>
        OwnShown(sourcePath, extras) is { } own ? PhotoPath(own) : NullIfEmpty(sourcePath);

    private static string? NullIfEmpty(string? path) => string.IsNullOrWhiteSpace(path) ? null : path;
}
