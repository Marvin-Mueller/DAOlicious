using DAOlicious.Data;

namespace DAOlicious.App.Core;

/// <summary>
/// What removing a planned meal does to the outbox. The plan holds a dish once per day and meal,
/// so the one meal on the screen can stand for several waiting plan changes; all of them go, or
/// the next one would bring the meal back.
/// </summary>
/// <param name="Dropped">Waiting changes the server never saw: they just disappear.</param>
/// <param name="Removal">The change that takes the meal off the server's plan; null when the server cannot have it.</param>
internal sealed record MealUndo(IReadOnlyList<OutboxEntry> Dropped, MealRemoved? Removal)
{
    /// <summary>Removes the meal shown as <paramref name="mealId"/>, given the server's last plan and what waits on top of it. Pure.</summary>
    public static MealUndo Of(string mealId, IReadOnlyList<PlannedMeal> stored, IReadOnlyList<OutboxEntry> waiting)
    {
        if (DishOf(mealId, stored, waiting) is not { } dish)
        {
            return new MealUndo([], new MealRemoved(mealId));
        }

        // A moved dish is no longer where it was planned, so its plans cannot be found by day and meal:
        // everything goes out in order then, the removal last.
        if (waiting.Any(e => e.Change is MealMoved moved && (DishOf(moved.MealId, stored, waiting)?.RecipeId ?? dish.RecipeId) == dish.RecipeId))
        {
            return new MealUndo([], new MealRemoved(LastName(mealId, stored, waiting)));
        }

        var onServer = stored.FirstOrDefault(m => (m.Day, m.Meal, m.RecipeId) == dish)?.Id;
        var plans = waiting.Where(e => IsPlanOf(e, dish)).ToList();
        HashSet<string> names = [with(StringComparer.Ordinal), .. plans.Select(e => ((MealPlanned)e.Change).LocalId)];
        if (onServer is not null)
        {
            _ = names.Add(onServer);
        }

        // Before an earlier removal the dish was another meal, and that removal already waits.
        var removedBefore = waiting.LastOrDefault(e => e.Change is MealRemoved removed && names.Contains(removed.MealId))?.Seq;
        var since = waiting.Where(e => removedBefore is null || e.Seq > removedBefore).ToList();
        // A plan that was sent goes again when its answer got lost, and may then create the meal
        // anew under another id than the stored one. Named after that plan, the removal waits for
        // its answer and gets the id the server really gave.
        var id = (since.LastOrDefault(e => e.Sent && IsPlanOf(e, dish))?.Change as MealPlanned)?.LocalId
            ?? (removedBefore is null ? onServer : null);
        return new MealUndo(
            [.. since.Where(e => !e.Sent && (IsPlanOf(e, dish) || (e.Change is LeftoversSet set && names.Contains(set.MealId))))],
            id is null ? null : new MealRemoved(id));
    }

    /// <summary>The meal named after its last waiting plan, which may create it anew under another id than the stored one.</summary>
    private static string LastName(string mealId, IReadOnlyList<PlannedMeal> stored, IReadOnlyList<OutboxEntry> waiting)
    {
        var shown = PendingChanges.ShownIds(stored, waiting.Select(e => e.Change));
        return waiting.Select(e => e.Change).OfType<MealPlanned>().LastOrDefault(p => shown(p.LocalId) == shown(mealId))?.LocalId ?? mealId;
    }

    private static (DateOnly Day, MealSlot Meal, string RecipeId)? DishOf(string mealId, IReadOnlyList<PlannedMeal> stored, IReadOnlyList<OutboxEntry> waiting)
    {
        if (waiting.Select(e => e.Change).OfType<MealPlanned>().FirstOrDefault(p => p.LocalId == mealId) is { } planned)
        {
            return (planned.Day, planned.Meal, planned.RecipeId);
        }

        return stored.FirstOrDefault(m => m.Id == mealId) is { } meal ? (meal.Day, meal.Meal, meal.RecipeId) : null;
    }

    private static bool IsPlanOf(OutboxEntry entry, (DateOnly Day, MealSlot Meal, string RecipeId) dish) =>
        entry.Change is MealPlanned planned && (planned.Day, planned.Meal, planned.RecipeId) == dish;
}
