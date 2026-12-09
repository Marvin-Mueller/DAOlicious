using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// What the substitute sheet needs to offer "Für dieses Rezept nehmen" (docs/features/substitutes.md
/// decision 7): the stored keys of the flag's candidates (German names, aligned with the shown
/// list) and the substitute the household picked for this recipe.
/// </summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Original">The ingredient's key (<see cref="SubstituteRanking.OriginalKey"/>).</param>
/// <param name="Keys">German name per candidate, in the order of the shown flag's candidates.</param>
/// <param name="Picked">The picked substitute's German name, or null for the suggestion.</param>
public sealed record SubstitutePickView(string RecipeId, string Original, IReadOnlyList<string> Keys, string? Picked)
{
    /// <summary>
    /// The view for a flag of the recipe as shown, or null when there is nothing to pick (one
    /// candidate, or the stored recipe no longer has the flag). The keys come from the German
    /// detail: a translated recipe's candidate lists are aligned with it (same ranking).
    /// </summary>
    public static SubstitutePickView? For(string recipeId, FlaggedIngredientDto shown, IRecipeQuery recipes, SubstitutePickStore picks)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(picks);
        if (shown.Alternatives is not { Count: > 1 } candidates)
        {
            return null;
        }

        var original = SubstituteRanking.OriginalKey(shown);
        var german = recipes.GetById(recipeId)?.Flags
            .FirstOrDefault(f => Same(SubstituteRanking.OriginalKey(f), original) && f.Alternatives?.Count == candidates.Count);
        if (german?.Alternatives is not { } keys)
        {
            return null;
        }

        var picked = picks.ForRecipe(recipeId).FirstOrDefault(p => Same(p.Original, original))?.Substitute;
        return new SubstitutePickView(recipeId, original, [.. keys.Select(k => k.ToDisplay)], picked);
    }

    /// <summary>The stored key of a shown candidate, or null when it is not in the list.</summary>
    public string? KeyOf(FlaggedIngredientDto shown, SubstitutionDto candidate)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(candidate);
        var all = shown.Alternatives ?? [];
        for (var i = 0; i < all.Count && i < Keys.Count; i++)
        {
            if (Same(all[i].ToDisplay, candidate.ToDisplay))
            {
                return Keys[i];
            }
        }

        return null;
    }

    /// <summary>True when the household picked this candidate for the recipe.</summary>
    public bool IsPicked(FlaggedIngredientDto shown, SubstitutionDto candidate) =>
        Picked is not null && KeyOf(shown, candidate) is { } key && Same(key, Picked);

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
