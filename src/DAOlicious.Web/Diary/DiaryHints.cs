using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Gathers what the pattern hints count for one person (ADR 0025): the diary's meals with
/// their complaints, plus "Tolerated it?" answers for recipes that are not in the diary that
/// day or the day before, as a dinner is often answered after midnight (an answer is explicit, so it
/// also counts when the logged meal's day is unknown, and a "no" counts for the logged meal).
/// Free-text meals count through names the collection or the diary already knows.
/// Only reads stored data; the counting itself is <see cref="DiaryPatterns"/>.
/// </summary>
public static class DiaryHints
{
    /// <summary>The meals to count for a person.</summary>
    /// <param name="entries">The person's diary entries.</param>
    /// <param name="tried">The person's "Tolerated it?" answers by recipe id.</param>
    /// <param name="recipes">Recipe read path (stored lines and flags).</param>
    /// <param name="localDate">Date of a moment in the household's zone.</param>
    public static IReadOnlyList<CountedMeal> Meals(
        IReadOnlyList<DiaryEntry> entries,
        IReadOnlyList<(string RecipeId, TriedEntry Answer)> tried,
        IRecipeQuery recipes,
        Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(tried);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(localDate);

        var known = new Dictionary<string, FoodLoads>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in recipes.IngredientNames())
        {
            _ = known.TryAdd(name, FoodLoads.None);
        }

        foreach (var food in entries.SelectMany(e => e.Foods ?? []))
        {
            known[food.Name] = known.GetValueOrDefault(food.Name) | food.Loads;
        }

        var meals = DiaryPatterns.FromEntries(entries, text => DiaryPatterns.FoodsOfText(text, known), localDate).ToList();
        // The same meals in the same order as in "meals".
        var hasOutcome = DiaryPatterns.Known(entries, localDate);
        var counted = entries.Where(e => e.Kind == DiaryKind.Meal && hasOutcome(e)).ToList();
        var recorded = DiaryPatterns.RecordedDays(entries, localDate);
        var followed = DiaryPatterns.ComplaintsAfter(entries);
        var marked = DiaryDays.Marked(entries, localDate);
        foreach (var (recipeId, answer) in tried)
        {
            // "All good" right after cooking knows no more than a logged meal: it counts by what the diary says of the hours after.
            var early = answer.Early;
            if (early && !followed(answer.At!.Value) && !recorded.Contains(localDate(answer.At.Value)))
            {
                continue;
            }

            // A meal of the answer's own day is meant first, also one whose outcome is not known yet.
            var on = entries.Any(e => e.Kind == DiaryKind.Meal && e.RecipeId == recipeId && localDate(e.At) == answer.On) ? answer.On : answer.On.AddDays(-1);
            var index = counted.FindIndex(e => e.RecipeId == recipeId && localDate(e.At) == on);
            if (index >= 0)
            {
                // The one meal keeps the answer: a "no" must not vanish behind a meal logged as fine, nor complaints behind an "all good".
                meals[index] = meals[index] with { FollowedByComplaints = meals[index].FollowedByComplaints || !answer.Tolerated };
            }
            else if (recipes.GetById(recipeId) is { } recipe)
            {
                var foods = DiaryFoods.Snapshot(recipe.Ingredients.Select(i => i.CanonicalName), recipe.Flags.Select(RecipeEvaluation.ToDomain));
                meals.Add(new CountedMeal(foods, !answer.Tolerated || (early && followed(answer.At!.Value)), answer.On, marked.ContainsKey(answer.On) ? answer.On : null));
            }
        }

        return meals;
    }

    /// <summary>The person's "Tolerated it?" answers from the recipe extras.</summary>
    public static IReadOnlyList<(string RecipeId, TriedEntry Answer)> TriedBy(IReadOnlyDictionary<string, RecipeExtras> extras, string personId)
    {
        ArgumentNullException.ThrowIfNull(extras);
        return
        [
            .. extras
                .Select(kv => (kv.Key, Answer: kv.Value.Tried?.FirstOrDefault(t => t.PersonId == personId)))
                .Where(x => x.Answer is not null)
                .Select(x => (x.Key, x.Answer!)),
        ];
    }
    /// <summary>
    /// Foods of the person's logged and answered recipes that carry a trait the person avoids
    /// without a published threshold (allergen, diet): never offered as "fine up to X g"
    /// (docs/features/personal-thresholds.md rule 2). Reads the stored flags of those recipes only.
    /// </summary>
    public static IReadOnlySet<string> NotByAmount(
        IReadOnlyList<DiaryEntry> entries,
        IReadOnlyList<(string RecipeId, TriedEntry Answer)> tried,
        IRecipeQuery recipes,
        IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(tried);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(settings);
        var avoided = settings.EffectiveAvoid & ~TraitDoseRule.Dosable;
        var ids = entries.Select(e => e.RecipeId).Concat(tried.Select(t => t.RecipeId)).OfType<string>().Distinct(StringComparer.Ordinal);
        return ids
            .Select(id => recipes.GetById(id))
            .OfType<RecipeDetail>()
            .SelectMany(r => r.Flags.Select(RecipeEvaluation.ToDomain))
            .Where(f => f.CanonicalName is not null && ((f.Contains | f.MayContain) & avoided) != FoodTraits.None)
            .Select(f => f.CanonicalName!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
