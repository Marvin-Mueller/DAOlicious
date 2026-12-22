using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// Web paths of the two kinds of recipe pictures. The app API serves both under its own prefix, so
/// the native app asks for a picture with the path the recipe names.
/// </summary>
public static partial class RecipePhotoPaths
{
    /// <summary>Pictures from the recipe's source, downloaded by the ingest.</summary>
    public const string Source = "/recipe-images/";

    /// <summary>The household's own photos.</summary>
    public const string Own = "/recipes/photo/";

    /// <summary>The kind (<see cref="Source"/> or <see cref="Own"/>) and file name a path names; null when it is no recipe picture.</summary>
    /// <param name="path">The path, not escaped.</param>
    public static (string Kind, string Name)? Parse(string? path) =>
        path is not null && Pattern().Match(path) is { Success: true } match ? (match.Groups[1].Value, match.Groups[2].Value) : null;

    // The name becomes a file name on the device: no separators, and no leading dot (".." among them).
    [GeneratedRegex(@"^(/recipe-images/|/recipes/photo/)([\w-][\w.-]*)\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
