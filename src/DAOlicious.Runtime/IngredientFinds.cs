using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Which stored alternatives of a hard-to-find line fit "Today for" (docs/features/hard-to-find.md).
/// Same rule as a substitute that fits one person (<see cref="PartialSubstitution.IsFineFor"/>), over the
/// load each alternative carries; no lookup, no scoring.
/// </summary>
public static class IngredientFinds
{
    /// <summary>
    /// The alternatives that fit everyone in the audience, in stored order (best first); an empty
    /// audience gets all of them.
    /// </summary>
    public static IReadOnlyList<SubstitutionDto> FittingAlternatives(IngredientFind find, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(find);
        ArgumentNullException.ThrowIfNull(audience);

        // The alternative replaces the whole line, so it is judged by its own load alone.
        var line = RecipeEvaluation.ToDomain(new FlaggedIngredientDto(
            find.Key, nameof(StructuralRole.Supporting), nameof(ToleranceClass.WellTolerated), [], false, nameof(LactoseLoad.None), null));
        return [.. find.Alternatives.Where(a =>
        {
            var candidate = RecipeEvaluation.ToDomain(a);
            return audience.All(person => PartialSubstitution.IsFineFor(candidate, line, person));
        })];
    }

    /// <summary>The stored find for the line at <paramref name="index"/>, or null.</summary>
    public static IngredientFind? FindAt(this RecipeDetail recipe, int index)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Finds?.FirstOrDefault(f => f.Line == index);
    }
}
