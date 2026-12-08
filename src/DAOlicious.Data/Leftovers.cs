namespace DAOlicious.Data;

/// <summary>Where a planned dish sits in a run of the same dish on consecutive days.</summary>
public enum LeftoverRole
{
    /// <summary>Cooked today, the same dish is planned for the next day: freeze the rest right away.</summary>
    CookedAhead = 0,

    /// <summary>The same dish was planned for the day before: likely eaten as leftovers.</summary>
    FromYesterday = 1,

    /// <summary>Cooked as a batch for later days or the freezer (meal prep): freeze what is not eaten today.</summary>
    CookedForLater = 2,

    /// <summary>Eaten from a batch cooked more than a day before: thaw it in the fridge the evening before.</summary>
    FromBatch = 3,
}

/// <summary>
/// Leftovers in the week plan (histamine guidance). Histamine builds up in cooked food kept
/// in the fridge, so the same dish on two days in a row deserves a calm hint for parties with
/// someone histamine-sensitive. Pure runtime rule over the stored plan and the party's
/// settings (ADR 0001): no lookup, no scoring.
/// </summary>
public static class Leftovers
{
    /// <summary>
    /// Entries that are part of a pair "same recipe on day d and day d + 1" where the later
    /// meal is eaten by a histamine-sensitive party (<paramref name="sensitive"/>). Both
    /// entries of such a pair get a role; an entry in the middle of a longer run counts as
    /// <see cref="LeftoverRole.FromYesterday"/>. Pairs may span two weeks, so pass the whole plan.
    /// </summary>
    /// <param name="plan">Planned meals (any order).</param>
    /// <param name="sensitive">Whether the party of a meal has someone histamine-sensitive.</param>
    public static IReadOnlyDictionary<string, LeftoverRole> Roles(IEnumerable<PlannedMeal> plan, Func<PlannedMeal, bool> sensitive)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(sensitive);

        var meals = plan.ToList();
        // A meal from the freezer is no leftover of a fresh cooking (wish 24c): it has its own hint.
        var byRecipeDay = meals.Where(m => !m.FromFreezer).ToLookup(m => (m.RecipeId, m.Day));
        var roles = new Dictionary<string, LeftoverRole>(StringComparer.Ordinal);
        foreach (var later in meals.Where(m => !m.FromFreezer && sensitive(m)))
        {
            var earlier = byRecipeDay[(later.RecipeId, later.Day.AddDays(-1))].ToList();
            if (earlier.Count == 0)
            {
                continue;
            }

            roles[later.Id] = LeftoverRole.FromYesterday;
            foreach (var first in earlier)
            {
                _ = roles.TryAdd(first.Id, LeftoverRole.CookedAhead);
            }
        }

        // Meal prep (docs/features/meal-prep.md): batches for later days or the freezer get the wider wording.
        foreach (var (id, batch) in CookOnce.CookedIn(meals))
        {
            var meal = meals.First(m => m.Id == id);
            if (meal.Day > batch.Day.AddDays(1) && sensitive(meal))
            {
                roles[id] = LeftoverRole.FromBatch;
                roles[batch.Id] = LeftoverRole.CookedForLater;
            }
        }

        // A meal cooked in another one is no batch, even with freezer portions left from before.
        var linked = CookOnce.CookedIn(meals);
        foreach (var batch in meals.Where(m => m.FreezerPortions > 0 && !linked.ContainsKey(m.Id) && sensitive(m)))
        {
            roles[batch.Id] = LeftoverRole.CookedForLater;
        }

        return roles;
    }

    /// <summary>Whether the role belongs to a meal eaten from an earlier cooking (nothing to buy or cook fresh).</summary>
    public static bool EatsEarlierCooking(this LeftoverRole role) => role is LeftoverRole.FromYesterday or LeftoverRole.FromBatch;
}
