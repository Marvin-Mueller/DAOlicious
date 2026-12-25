using System.Text.Json;

namespace DAOlicious.Web.Import;

/// <summary>A food of a recipe being added; without an icon the name stands alone.</summary>
public sealed record SketchFood(string Name, string? Icon = null);

/// <summary>
/// What is known of a recipe while it is still being added, shown to whoever waits
/// (<c>ImportStatus.razor</c>). The picture comes from the look at the link
/// (<see cref="LinkPreview"/>), the ingredients from the running import.
/// </summary>
/// <param name="Title">The recipe's title.</param>
/// <param name="Image">A small inline picture (<c>data:</c>).</param>
/// <param name="Ingredients">The ingredient lines as the page writes them.</param>
/// <param name="Foods">The same lines as pictures with a short name (<c>recipe_sketch.py</c>).</param>
/// <param name="Minutes">Total time.</param>
/// <param name="Servings">Portions the amounts are for.</param>
/// <param name="Steps">The steps, long ones cut.</param>
public sealed record ImportSketch(
    string? Title, string? Image = null, IReadOnlyList<string>? Ingredients = null,
    IReadOnlyList<SketchFood>? Foods = null, int? Minutes = null, int? Servings = null, IReadOnlyList<string>? Steps = null)
{
    private const string Prefix = "Found: ";

    /// <summary>This sketch, completed by what <paramref name="newer"/> knows.</summary>
    public ImportSketch With(ImportSketch newer)
    {
        ArgumentNullException.ThrowIfNull(newer);
        return new ImportSketch(newer.Title ?? Title, newer.Image ?? Image, newer.Ingredients ?? Ingredients,
            newer.Foods ?? Foods, newer.Minutes ?? Minutes, newer.Servings ?? Servings, newer.Steps ?? Steps);
    }

    /// <summary>The recipe an import read from its page (<c>Found: {json}</c> on stdout), or null for any other line.</summary>
    public static ImportSketch? ParseLine(string? line)
    {
        if (line?.StartsWith(Prefix, StringComparison.Ordinal) != true)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ImportSketch>(line[Prefix.Length..], JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
