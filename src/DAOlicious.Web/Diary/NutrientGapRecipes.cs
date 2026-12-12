using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>A nutrient gap of the running phase with the household recipes it names.</summary>
/// <param name="Gap">The counted comparison.</param>
/// <param name="Recipes">Up to three recipes that suit the person and bring more of it.</param>
public sealed record NutrientGapView(NutrientGap Gap, IReadOnlyList<GapRecipe> Recipes);

/// <summary>
/// Gathers the recipes a nutrient gap names (wish 44b, docs/features/nutrient-gaps.md point 5): every
/// recipe of the collection evaluated for the person alone, with one serving as the recipe page
/// shows it for them (their substitutes, the household's servings correction first). Only reads
/// stored values; the choice itself is <see cref="GapRecipes"/>. Runs only when there is a gap.
/// </summary>
public static class NutrientGapRecipes
{
    /// <summary>The gaps with their recipes; empty without gaps (then no recipe is read).</summary>
    public static IReadOnlyList<NutrientGapView> For(
        IReadOnlyList<NutrientGap> gaps,
        IntoleranceSettings settings,
        IRecipeQuery recipes,
        RecipeExtrasStore extras,
        ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(gaps);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        if (gaps.Count == 0)
        {
            return [];
        }

        var candidates = recipes.Query(new RecipeFilter(HideRed: false, Language: language))
            .Select(r => recipes.GetById(r.Id, language))
            .OfType<RecipeDetail>()
            .Select(stored =>
            {
                var recipe = stored.EvaluatedFor([settings]);
                var servings = extras.Get(stored.Id).Servings ?? stored.Servings;
                return (stored.Id, stored.Title, recipe.Verdict, recipe.Uncertain, DiaryNutrition.Snapshot(recipe.NutritionPerServing(servings)));
            })
            .ToList();
        return [.. gaps.Select(gap => new NutrientGapView(gap, GapRecipes.Pick(candidates, gap.Nutrient)))];
    }
}
