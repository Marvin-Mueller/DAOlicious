namespace DAOlicious.Data;

/// <summary>Where a planned dish sits in a run of the same dish on consecutive days.</summary>
public enum LeftoverRole
{
    /// <summary>Cooked today, the same dish is planned for the next day: freeze the rest right away.</summary>
    CookedAhead = 0,

    /// <summary>The same dish was planned for the day before: likely eaten as leftovers.</summary>
    FromYesterday = 1,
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
        var byRecipeDay = meals.ToLookup(m => (m.RecipeId, m.Day));
        var roles = new Dictionary<string, LeftoverRole>(StringComparer.Ordinal);
        foreach (var later in meals.Where(sensitive))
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

        return roles;
    }
}
