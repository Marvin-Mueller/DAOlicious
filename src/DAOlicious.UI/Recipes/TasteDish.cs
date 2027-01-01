using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>What the learned taste knows about a dish: stored names only (docs/features/learned-taste.md).</summary>
/// <param name="Id">Recipe id.</param>
/// <param name="Names">Canonical ingredient names.</param>
/// <param name="Mains">The names among them that define the dish.</param>
/// <param name="Tags">Categories of the dish.</param>
/// <param name="TranslatedNames">The ingredients in the shown language, for "does not like" words typed in it; null in German.</param>
public sealed record TasteDish(
    string Id, IReadOnlyList<string> Names, IReadOnlyList<string> Mains, IReadOnlyList<string> Tags, IReadOnlyList<string>? TranslatedNames = null)
{
    /// <summary>The dish of a list row, with the household's own categories.</summary>
    public static TasteDish Of(RecipeListItem recipe, RecipeExtras? extras)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return new(recipe.Id, recipe.CanonicalNames ?? [], recipe.MainIngredients ?? [], RecipeTags.Effective(recipe.Tags, extras), recipe.TranslatedNames);
    }

    /// <summary>A dish the household does not have yet, from its rated lines.</summary>
    public static TasteDish Of(string id, IReadOnlyList<RecipeIngredientDto> lines) =>
        new(id, [.. lines.Select(l => l.CanonicalName)], [.. lines.Where(l => l.Role == nameof(StructuralRole.Defining)).Select(l => l.CanonicalName)], []);

    /// <summary>
    /// What the dish is made of, each with its weight inside the dish: a defining ingredient says
    /// most about how it tastes.
    /// </summary>
    internal IReadOnlyDictionary<string, double> Parts()
    {
        var parts = new Dictionary<string, double>(StringComparer.Ordinal);
        Add(Tags.Select(t => "#" + t), 1);
        Add(Names, 1);
        Add(Mains, 3);
        return parts;

        void Add(IEnumerable<string> names, double weight)
        {
            foreach (var key in names.Select(TasteRule.Normalize).Where(k => k.Length > 0))
            {
                parts[key] = weight;
            }
        }
    }
}

/// <summary>A dish that was on the table, and who ate it.</summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Day">The day it was planned for.</param>
/// <param name="People">Ids of the people it was planned for.</param>
public sealed record EatenDish(string RecipeId, DateOnly Day, IReadOnlyCollection<string> People);

/// <summary>A dish that was exchanged for another one before it came to the table.</summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="People">Ids of the people it was planned for.</param>
public sealed record SwappedDish(string RecipeId, IReadOnlyCollection<string> People);

/// <summary>What one person picked in a vote that is over, out of which dishes.</summary>
/// <param name="PersonId">The person.</param>
/// <param name="Picked">The recipe they picked.</param>
/// <param name="Offered">Every candidate of the vote.</param>
public sealed record TasteBallot(string PersonId, string Picked, IReadOnlyList<string> Offered);

/// <summary>An ingredient the app thinks somebody likes or does not like.</summary>
/// <param name="Key">Its name as the taste compares it (<see cref="TasteRule.Normalize"/>).</param>
/// <param name="Liking">From -1 to 1.</param>
/// <param name="TakenBack">The person said it is not so.</param>
public sealed record LearnedFood(string Key, double Liking, bool TakenBack = false);
