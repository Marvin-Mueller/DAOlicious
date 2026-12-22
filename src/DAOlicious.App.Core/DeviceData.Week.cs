using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.App.Core;

/// <summary>What the week plan needs beside the plan itself.</summary>
public sealed partial class DeviceData
{
    /// <summary>
    /// Whether today's dish is in the diary of everyone it was planned for; null on another day, when
    /// this account may write nobody's diary among them, and until the recipes are here: the entry would lack its foods.
    /// </summary>
    /// <param name="meal">The planned dish.</param>
    public bool? IsCooked(PlannedMeal meal)
    {
        ArgumentNullException.ThrowIfNull(meal);
        return meal.Day == LocalToday && HasRecipes && Eaters(meal) is { Count: > 0 } eaters ? NotLogged(meal, eaters).Count == 0 : null;
    }

    /// <summary>"Cooked": today's dish goes into the diary of everyone it was planned for who does not have it yet.</summary>
    /// <param name="meal">The planned dish.</param>
    public void LogCooked(PlannedMeal meal)
    {
        ArgumentNullException.ThrowIfNull(meal);
        if (IsCooked(meal) != false)
        {
            return;
        }

        // A deleted recipe still names the dish, as on the web.
        var recipe = Recipe(meal.RecipeId);
        foreach (var person in NotLogged(meal, Eaters(meal)))
        {
            LogMeal(person.Id, _time.GetUtcNow(), recipe, recipe is null ? meal.RecipeTitle : null);
        }
    }

    /// <summary>
    /// The dishes among the plan changes the server did not take; empty when none of them can be
    /// named, null when it took all.
    /// </summary>
    public IReadOnlyList<string>? RefusedMeals()
    {
        var refused = Refused().Where(change => change.Lane == OutboxLane.Plan).ToList();
        if (refused.Count == 0)
        {
            return null;
        }

        var plan = WeekPlan()?.Meals ?? [];
        return
        [
            .. refused.Select(change => change switch
            {
                MealPlanned planned => planned.RecipeTitle,
                MealMoved moved => plan.FirstOrDefault(m => m.Id == moved.MealId)?.RecipeTitle,
                _ => null,
            }).OfType<string>().Distinct(StringComparer.Ordinal),
        ];
    }

    /// <summary>The planned dish with this id, also the id it had on this device before the server gave it one; null when it is not in the plan.</summary>
    /// <param name="mealId">The id a page was opened with.</param>
    public PlannedMeal? PlannedMeal(string mealId)
    {
        var id = _store.ServerMealId(mealId);
        return WeekPlan()?.Meals.FirstOrDefault(m => m.Id == id);
    }

    private DateOnly LocalToday => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    private IReadOnlyList<PersonProfile> Eaters(PlannedMeal meal)
    {
        var mayWrite = (Diary()?.People ?? []).Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        return [.. (Household?.Party(meal.AudienceKey).People ?? []).Where(p => mayWrite.Contains(p.Id))];
    }

    private IReadOnlyList<PersonProfile> NotLogged(PlannedMeal meal, IReadOnlyList<PersonProfile> eaters)
    {
        var entries = Diary()?.Entries ?? [];
        return CookedMeals.Open(
            eaters,
            person => [.. entries.Where(e => e.PersonId == person)],
            meal,
            at => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone).DateTime));
    }
}
