namespace DAOlicious.Domain;

/// <summary>
/// The nutrient values of one eaten serving, snapshotted when the meal is logged (ADR 0031,
/// point 8), so totals and the doctor report do not change when a recipe is re-rated, edited
/// or deleted.
/// </summary>
/// <param name="Values">Values of the eaten serving, rounded to one decimal.</param>
/// <param name="Rough">Not every line was counted ("rough estimate", ADR 0031, point 4).</param>
public sealed record MealNutrition(Nutrients Values, bool Rough = false);

/// <summary>Summed values of several meals and how many of them carried values.</summary>
/// <param name="Values">Sum of the meals with values.</param>
/// <param name="Counted">Meals with values.</param>
/// <param name="Meals">All meals in the sum, with or without values.</param>
public sealed record NutritionTotal(Nutrients Values, int Counted, int Meals)
{
    /// <summary>Every meal carried values.</summary>
    public bool Complete => Counted == Meals;
}

/// <summary>Energy and nutrients of one week of a diary.</summary>
/// <param name="Monday">First day of the week.</param>
/// <param name="Total">Sum of the week's meals.</param>
/// <param name="Days">Days of the week with at least one counted meal.</param>
public sealed record WeekNutrition(DateOnly Monday, NutritionTotal Total, int Days);

/// <summary>
/// Nutrition in the food diary (wish 12f, ADR 0031): the snapshot of a logged meal and the
/// sums per day, per week and per period. Pure: it only adds what the entries carry.
/// </summary>
public static class DiaryNutrition
{
    /// <summary>
    /// The snapshot for one serving as the recipe page shows it for the person; null when the
    /// values are too uncertain to show (below 80 % of the lines) or unknown.
    /// </summary>
    public static MealNutrition? Snapshot(NutritionPerServing? serving) =>
        serving is { Certainty: not NutritionCertainty.None } s
            ? new MealNutrition(Nutrients.FromArray(s.Values.ToArray()), s.Certainty == NutritionCertainty.Rough)
            : null;

    /// <summary>Sum of the meals among <paramref name="entries"/>; null when no meal carries values.</summary>
    public static NutritionTotal? Total(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var meals = entries.Where(e => e.Kind == DiaryKind.Meal).ToList();
        var counted = meals.Where(m => m.Nutrition is not null).ToList();
        return counted.Count == 0
            ? null
            : new NutritionTotal(counted.Aggregate(Nutrients.Zero, (sum, m) => sum + m.Nutrition!.Values), counted.Count, meals.Count);
    }

    /// <summary>
    /// Average per day over the days that have at least one counted meal (a day without any
    /// values says nothing about what was eaten); null when no day has values.
    /// </summary>
    /// <param name="entries">The entries of the period.</param>
    /// <param name="localDate">Local calendar day of a moment (the household's zone).</param>
    public static (Nutrients PerDay, int Days, int Uncounted)? DailyAverage(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        var meals = entries.Where(e => e.Kind == DiaryKind.Meal).ToList();
        var days = meals.Where(m => m.Nutrition is not null).Select(m => localDate(m.At)).Distinct().Count();
        if (days == 0)
        {
            return null;
        }

        var total = Total(meals)!;
        return (total.Values.Scale(1m / days), days, total.Meals - total.Counted);
    }

    /// <summary>Sums per calendar week (Monday first), newest week first; weeks without values are left out.</summary>
    /// <param name="entries">The entries of the period.</param>
    /// <param name="localDate">Local calendar day of a moment (the household's zone).</param>
    public static IReadOnlyList<WeekNutrition> Weeks(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        return [.. entries
            .Where(e => e.Kind == DiaryKind.Meal)
            .GroupBy(e => MondayOf(localDate(e.At)))
            .Select(week => (Monday: week.Key, Total: Total(week), Days: week.Where(m => m.Nutrition is not null).Select(m => localDate(m.At)).Distinct().Count()))
            .Where(w => w.Total is not null)
            .OrderByDescending(w => w.Monday)
            .Select(w => new WeekNutrition(w.Monday, w.Total!, w.Days))];
    }

    /// <summary>Monday of the week that contains <paramref name="day"/>.</summary>
    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
