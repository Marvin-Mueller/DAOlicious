using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// An ingredient list somebody typed, as the ingest rated it (<c>daolicious_ingest.host_list</c>):
/// a recipe that is in no database. The verdict for the people comes at runtime, like for every
/// recipe (<see cref="RecipeEvaluation.EvaluatedFor"/>).
/// </summary>
/// <param name="Lines">The list as a recipe without source, with the dish's name if one stood on top.</param>
/// <param name="Headings">The lines that may be a name instead of a food ("Lasagne", "Für die Sauce"), each as a list of its own.</param>
public sealed record RatedList(RecipeDetail Lines, IReadOnlyList<RecipeDetail> Headings)
{
    /// <summary>Lines of a photo or page that were hard to read: nobody can rely on their rating.</summary>
    public IReadOnlyList<string> Uncertain { get; init; } = [];

    /// <summary>The rated list, or null when the JSON cannot be read completely.</summary>
    /// <param name="json">Content of <c>rated.json</c>.</param>
    public static RatedList? Read(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var ingredients = SqliteRecipeQuery.DeserializeIngredients(root.GetProperty("ingredients").GetRawText());
            var flags = SqliteRecipeQuery.DeserializeFlags(root.GetProperty("flags").GetRawText());
            // Flags that cannot be read would call a problem fine: no answer then.
            if (ingredients.Length == 0 || (flags.Length == 0 && root.GetProperty("flags").GetArrayLength() > 0)
                || root.GetProperty("flags_version").GetInt32() != RecipeDbSchema.FlagsVersion)
            {
                return null;
            }

            var headings = root.GetProperty("headings").EnumerateArray().Select(h => h.GetInt32()).ToHashSet();
            var lines = ingredients.Where((_, i) => !headings.Contains(i)).ToList();
            var onlyHeadings = ingredients.Where((_, i) => headings.Contains(i))
                .Where(h => !lines.Exists(line => IsSame(line.CanonicalName, h.CanonicalName))).ToList();
            return new RatedList(
                Detail(root.GetProperty("title").GetString() ?? "", lines, [.. flags.Where(f => !onlyHeadings.Exists(h => IsSame(h.CanonicalName, f.CanonicalName)))]),
                [.. onlyHeadings.Select(h => Detail("", [h], [.. flags.Where(f => IsSame(h.CanonicalName, f.CanonicalName))]))])
            {
                Uncertain = root.TryGetProperty("uncertain", out var uncertain) ? [.. uncertain.EnumerateArray().Select(u => u.GetString()).OfType<string>()] : [],
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }

    private static bool IsSame(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static RecipeDetail Detail(string title, IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<FlaggedIngredientDto> flags) =>
        new("", title, "", Verdict.Green, HasUnfixableCore: false, lines, flags, []);
}
