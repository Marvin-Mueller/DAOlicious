namespace DAOlicious.Data;

/// <summary>
/// What a reminder says (docs/plans/reminders.md, ADR 0049): the today card's "thaw it in the
/// fridge tonight" and "buy it fresh" lines, for one day and the meals the caller picks. The
/// today card and the daily push both read it, so a push never says something the app does not
/// show. Pure runtime rule over the stored plan, the pantry and the stored flags (ADR 0001): no
/// lookup, no scoring.
/// </summary>
public static class ReminderDigest
{
    /// <summary>The lines for <paramref name="today"/>.</summary>
    /// <param name="plan">The whole plan (any order): a batch cooked before today still feeds today.</param>
    /// <param name="today">The household's local date.</param>
    /// <param name="sensitive">Whether a meal's party has someone histamine-sensitive (the rule behind both lines).</param>
    /// <param name="recipe">The stored recipe of a meal's recipe id, or null when it is gone.</param>
    /// <param name="pantry">What is at home: covered lines are not bought, frozen rows want thawing.</param>
    /// <param name="concerns">
    /// Which meals the reader cares about (the push: meals whose party includes the person);
    /// null = every sensitive meal (the today card).
    /// </param>
    public static ReminderLines For(
        IReadOnlyList<PlannedMeal> plan,
        DateOnly today,
        Func<PlannedMeal, bool> sensitive,
        Func<PlannedMeal, RecipeDetail?> recipe,
        IReadOnlyList<PantryItem> pantry,
        Func<PlannedMeal, bool>? concerns = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(sensitive);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(pantry);
        bool Wanted(PlannedMeal m)
        {
            return sensitive(m) && (concerns is null || concerns(m));
        }

        var leftovers = Leftovers.Roles(plan, sensitive);
        List<FreshLine> fresh = [.. TodayGlance.FreshAhead(plan, today, leftovers)
            .Where(Wanted)
            .Select(m => (Meal: m, Recipe: recipe(m)))
            .Where(x => x.Recipe is not null)
            .Select(x => new FreshLine(x.Meal.Day, FreshBuying.Items(x.Recipe!, pantry)))
            .Where(l => l.Items.Count > 0)];
        // A dish from the freezer by its title, raw fish or meat frozen at home by name.
        List<string> thaw = [.. Thawing.Tomorrow(plan, today, leftovers)
            .Where(Wanted)
            .Select(m => (Meal: m, Recipe: recipe(m)))
            .Select(x => ThawNames(x.Meal, x.Recipe, pantry))
            .Where(names => names.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
        return new ReminderLines(thaw, fresh);
    }

    private static string ThawNames(PlannedMeal meal, RecipeDetail? recipe, IReadOnlyList<PantryItem> pantry) => (meal.FromFreezer, recipe) switch
    {
        (true, _) => recipe?.Title ?? meal.RecipeTitle,
        (false, null) => "",
        (false, { } r) => string.Join(", ", Thawing.FrozenAtHome(r, pantry)),
    };
}

/// <summary>The lines of one day's reminder: thaw tonight first (it is due soonest), then buy fresh.</summary>
/// <param name="Thaw">Names to thaw in the fridge tonight, one entry per meal of tomorrow.</param>
/// <param name="Fresh">Fish or meat to buy fresh, per planned day.</param>
public sealed record ReminderLines(IReadOnlyList<string> Thaw, IReadOnlyList<FreshLine> Fresh)
{
    /// <summary>What to take along across the border, or null.</summary>
    public TakeLine? Take { get; init; }

    /// <summary>True when there is nothing to say: then there is no push at all.</summary>
    public bool IsEmpty => Thaw.Count == 0 && Fresh.Count == 0 && Take is null;

    /// <summary>The kinds of the lines left after keeping only <paramref name="kinds"/>.</summary>
    public ReminderLines Only(IReadOnlyCollection<ReminderKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        return new(kinds.Contains(ReminderKind.Thaw) ? Thaw : [], kinds.Contains(ReminderKind.Fresh) ? Fresh : []) { Take = kinds.Contains(ReminderKind.TakeAlong) ? Take : null };
    }
}

/// <summary>Fish or meat for a planned day that wants buying on that day.</summary>
/// <param name="Day">The planned day.</param>
/// <param name="Items">The names, at most <see cref="FreshBuying.MaxNames"/>.</param>
public sealed record FreshLine(DateOnly Day, IReadOnlyList<string> Items);

/// <summary>What to take along on a trip across the border.</summary>
/// <param name="Day">Day of the trip.</param>
/// <param name="Items">Keys of the things.</param>
/// <param name="Packed">Keys of those already packed.</param>
public sealed record TakeLine(DateOnly Day, IReadOnlyList<string> Items, IReadOnlyList<string> Packed);

/// <summary>What a person can be reminded of (docs/plans/reminders.md, design point 2).</summary>
public enum ReminderKind
{
    /// <summary>Fish or meat planned in the next days: buy it on the day.</summary>
    Fresh = 0,

    /// <summary>Frozen fish, meat or a dish planned tomorrow: thaw it in the fridge tonight.</summary>
    Thaw = 1,

    /// <summary>Export slips, an ID and a cool bag before a trip across the border.</summary>
    TakeAlong = 2,
}
