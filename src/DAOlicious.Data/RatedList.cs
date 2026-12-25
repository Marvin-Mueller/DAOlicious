using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// An ingredient list somebody typed, as the ingest rated it (<c>daolicious_ingest.host_list</c>):
/// a recipe that is in no database. The verdict for the people comes at runtime, like for every
/// recipe (<see cref="RecipeEvaluation.EvaluatedFor"/>).
/// </summary>
public static class RatedList
{
    /// <summary>The list as a recipe without source (and mostly without title), or null when the JSON cannot be read completely.</summary>
    /// <param name="json">Content of <c>rated.json</c>.</param>
    public static RecipeDetail? Read(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var ingredients = SqliteRecipeQuery.DeserializeIngredients(root.GetProperty("ingredients").GetRawText());
            var flagsJson = root.GetProperty("flags").GetRawText();
            var flags = SqliteRecipeQuery.DeserializeFlags(flagsJson);
            // Flags that cannot be read would call a problem fine: no answer then.
            return ingredients.Length == 0 || (flags.Length == 0 && root.GetProperty("flags").GetArrayLength() > 0)
                || root.GetProperty("flags_version").GetInt32() != RecipeDbSchema.FlagsVersion
                    ? null
                    : new RecipeDetail("", root.GetProperty("title").GetString() ?? "", "", Verdict.Green, HasUnfixableCore: false, ingredients, flags, []);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }
}
