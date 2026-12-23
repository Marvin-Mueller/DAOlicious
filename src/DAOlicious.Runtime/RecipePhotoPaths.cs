using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// Web paths of the pictures: two kinds for recipes and the profile photos. The app API serves all of
/// them under its own prefix, so the native app asks for a picture with the path the page names.
/// </summary>
public static partial class RecipePhotoPaths
{
    /// <summary>Pictures from the recipe's source, downloaded by the ingest.</summary>
    public const string Source = "/recipe-images/";

    /// <summary>The household's own photos.</summary>
    public const string Own = "/recipes/photo/";

    /// <summary>The profile photos of the household's people.</summary>
    public const string Person = "/profile/photo/";

    /// <summary>The path of a person's photo; null without one, or when the stored name is no file name (a restored export).</summary>
    /// <param name="name">The file name in <c>PersonProfile.Photo</c>.</param>
    public static string? OfPerson(string? name) => name is not null && Parse(Person + name) is not null ? Person + name : null;

    /// <summary>The kind (<see cref="Source"/>, <see cref="Own"/> or <see cref="Person"/>) and file name a path names; null when it is no picture.</summary>
    /// <param name="path">The path, not escaped.</param>
    public static (string Kind, string Name)? Parse(string? path) =>
        path is not null && Pattern().Match(path) is { Success: true } match ? (match.Groups[1].Value, match.Groups[2].Value) : null;

    // The name becomes a file name on the device: no separators, and no leading dot (".." among them).
    [GeneratedRegex(@"^(/recipe-images/|/recipes/photo/|/profile/photo/)([\w-][\w.-]*)\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
