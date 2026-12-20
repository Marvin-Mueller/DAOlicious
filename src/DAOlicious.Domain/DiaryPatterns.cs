namespace DAOlicious.Domain;

/// <summary>A meal as the hints count it: its foods and whether complaints followed.</summary>
/// <param name="Foods">Foods of the meal (empty for free text that names nothing known).</param>
/// <param name="FollowedByComplaints">Complaints came within the window after it (or "not tolerated").</param>
/// <param name="On">Day of the meal (local date of the entry, or the day of the answer); null when unknown.</param>
/// <param name="MarkedDay">
/// The marked day that leaves the meal out of the counting (<see cref="DiaryDays"/>): its own day, or
/// the day of a complaint that followed it; null when it counts.
/// </param>
public sealed record CountedMeal(IReadOnlyList<DiaryFood> Foods, bool FollowedByComplaints, DateOnly? On = null, DateOnly? MarkedDay = null);

/// <summary>One hint: a food or a load class, in how many meals it was and how many were followed by complaints.</summary>
/// <param name="Food">Canonical food name; null for a load class.</param>
/// <param name="Load">The load class; <see cref="FoodLoads.None"/> for a food.</param>
/// <param name="WithComplaints">Meals with it that were followed by complaints.</param>
/// <param name="Meals">Meals with it.</param>
public sealed record DiaryHint(string? Food, FoodLoads Load, int WithComplaints, int Meals)
{
    /// <summary>Share of its meals that were followed by complaints.</summary>
    public double Rate => Meals == 0 ? 0 : (double)WithComplaints / Meals;
}

/// <summary>What the counting found (ADR 0025): hints, never a diagnosis.</summary>
/// <param name="Meals">Meals counted.</param>
/// <param name="MealsWithComplaints">Of those, followed by complaints.</param>
/// <param name="Enough">Whether there are enough entries to show hints at all.</param>
/// <param name="Suspects">Foods and load classes that came up before complaints noticeably more often than otherwise.</param>
/// <param name="Fine">Foods eaten often without complaints afterwards.</param>
/// <param name="LeftOut">Meals not counted because their day was marked (<see cref="DiaryDays"/>).</param>
/// <param name="LeftOutDays">The marked days those meals fell on or were followed on.</param>
public sealed record DiaryPatternResult(
    int Meals, int MealsWithComplaints, bool Enough, IReadOnlyList<DiaryHint> Suspects, IReadOnlyList<DiaryHint> Fine, int LeftOut = 0, int LeftOutDays = 0)
{
    /// <summary>Share of all meals followed by complaints.</summary>
    public double BaseRate => Meals == 0 ? 0 : (double)MealsWithComplaints / Meals;
}

/// <summary>
/// Pattern hints of the food diary (ADR 0025): pure, deterministic counting of logged meals
/// against complaints. A meal counts as "followed by complaints" when complaints were logged
/// within <see cref="Window"/> after it, and as without complaints only when its day was
/// recorded (<see cref="Known"/>). A food or load class is a suspect when it was in at
/// least <see cref="MinWithComplaints"/> such meals, at least half of its meals, and clearly
/// more often than meals in general. No probabilities, no "causes".
/// </summary>
public static class DiaryPatterns
{
    /// <summary>How long after a meal complaints count for it (histamine and lactose reactions mostly come within hours).</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(8);

    /// <summary>Hints only from this many meals on.</summary>
    public const int MinMeals = 10;

    /// <summary>... and this many meals followed by complaints.</summary>
    public const int MinMealsWithComplaints = 3;

    /// <summary>A suspect was in at least this many meals followed by complaints.</summary>
    public const int MinWithComplaints = 3;

    /// <summary>A food counts as fine after this many meals without complaints.</summary>
    public const int MinFineMeals = 4;

    /// <summary>A suspect's rate is at least this much above the rate of all meals.</summary>
    public const double MinLift = 0.25;

    /// <summary>At most this many foods per list.</summary>
    public const int MaxFoods = 6;

    /// <summary>The load classes the hints name, in display order.</summary>
    public static readonly IReadOnlyList<FoodLoads> Loads =
        [FoodLoads.Histamine, FoodLoads.Amines, FoodLoads.Liberator, FoodLoads.DaoBlocker, FoodLoads.Freshness, FoodLoads.Lactose];

    /// <summary>
    /// The person's timed meals with their outcome: complaints within <see cref="Window"/> after
    /// the meal (complaints at the same minute count, the meal was logged first). A meal without
    /// complaints afterwards counts only when its outcome is known (<see cref="Known"/>); a day
    /// without any entry about complaints is not read as a good day.
    /// </summary>
    /// <param name="entries">One person's diary entries (any order).</param>
    /// <param name="foodsOfText">Foods named by a free-text meal (known names only); null = none.</param>
    /// <param name="localDate">Day of a moment in the household's zone; null = the day of the stored offset.</param>
    public static IReadOnlyList<CountedMeal> FromEntries(
        IEnumerable<DiaryEntry> entries,
        Func<string, IReadOnlyList<DiaryFood>>? foodsOfText = null,
        Func<DateTimeOffset, DateOnly>? localDate = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var all = entries.ToList();
        var dayOf = localDate ?? DayOf;
        var followed = ComplaintsAfter(all);
        var known = Known(all, dayOf);
        var marked = DiaryDays.MarkedDayOf(all, dayOf);
        return
        [
            .. all.Where(e => e.Kind == DiaryKind.Meal && known(e)).Select(meal => new CountedMeal(
                meal.Foods ?? (foodsOfText is not null && meal.Title is { } text ? foodsOfText(text) : []),
                followed(meal.At),
                dayOf(meal.At),
                marked(meal.At))),
        ];
    }

    /// <summary>
    /// Whether a meal's outcome is known: complaints followed it, or its day has a complaint
    /// entry or was confirmed as without complaints (<see cref="DiaryKind.NoComplaints"/>).
    /// </summary>
    /// <param name="entries">One person's diary entries (any order).</param>
    /// <param name="localDate">Day of a moment in the household's zone; null = the day of the stored offset.</param>
    public static Func<DiaryEntry, bool> Known(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly>? localDate = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var all = entries.ToList();
        var dayOf = localDate ?? DayOf;
        var followed = ComplaintsAfter(all);
        var recorded = RecordedDays(all, dayOf);
        return meal => followed(meal.At) || recorded.Contains(dayOf(meal.At));
    }

    /// <summary>Days with a complaint entry or a confirmation "without complaints".</summary>
    public static IReadOnlySet<DateOnly> RecordedDays(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly>? localDate = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var dayOf = localDate ?? DayOf;
        return entries.Where(e => e.Kind is DiaryKind.Complaint or DiaryKind.NoComplaints).Select(e => dayOf(e.At)).ToHashSet();
    }

    /// <summary>Meals whose outcome is unknown (<see cref="Known"/>): they are not counted.</summary>
    public static int Unknown(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly>? localDate = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var all = entries.ToList();
        var known = Known(all, localDate);
        return all.Count(e => e.Kind == DiaryKind.Meal && !known(e));
    }

    /// <summary>Whether complaints were logged within <see cref="Window"/> after a moment (same minute counts).</summary>
    public static Func<DateTimeOffset, bool> ComplaintsAfter(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var complaints = entries.Where(e => e.Kind == DiaryKind.Complaint).Select(e => e.At).ToList();
        return at => complaints.Exists(c => c >= at && c <= at + Window);
    }

    private static DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(at.DateTime);

    /// <summary>
    /// Counts the meals and returns the hints. Meals of a marked day (<see cref="CountedMeal.MarkedDay"/>)
    /// are left out first; the minimums and the base rate apply to the meals that are left.
    /// </summary>
    public static DiaryPatternResult Count(IReadOnlyList<CountedMeal> counted)
    {
        ArgumentNullException.ThrowIfNull(counted);
        var meals = counted.Where(m => m.MarkedDay is null).ToList();
        var leftOut = counted.Count - meals.Count;
        var leftOutDays = counted.Select(m => m.MarkedDay).OfType<DateOnly>().Distinct().Count();
        var withComplaints = meals.Count(m => m.FollowedByComplaints);
        var enough = meals.Count >= MinMeals && withComplaints >= MinMealsWithComplaints;
        if (!enough)
        {
            return new(meals.Count, withComplaints, false, [], [], leftOut, leftOutDays);
        }

        var baseRate = (double)withComplaints / meals.Count;
        var foods = new Dictionary<string, (int With, int All)>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        var loads = Loads.ToDictionary(l => l, _ => (With: 0, All: 0));
        foreach (var meal in meals)
        {
            var mealLoads = FoodLoads.None;
            foreach (var food in meal.Foods.DistinctBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                mealLoads |= food.Loads;
                if (!foods.TryGetValue(food.Name, out var counts))
                {
                    order.Add(food.Name);
                }

                foods[food.Name] = (counts.With + (meal.FollowedByComplaints ? 1 : 0), counts.All + 1);
            }

            foreach (var load in Loads.Where(l => mealLoads.HasFlag(l)))
            {
                var (with, all) = loads[load];
                loads[load] = (with + (meal.FollowedByComplaints ? 1 : 0), all + 1);
            }
        }

        bool IsSuspect(int with, int all)
        {
            return with >= MinWithComplaints && (double)with / all >= Math.Max(0.5, baseRate + MinLift);
        }

        var foodHints = order.ConvertAll(n => new DiaryHint(n, FoodLoads.None, foods[n].With, foods[n].All));
        List<DiaryHint> suspects =
        [
            .. Loads.Where(l => IsSuspect(loads[l].With, loads[l].All)).Select(l => new DiaryHint(null, l, loads[l].With, loads[l].All)),
            .. foodHints.Where(h => IsSuspect(h.WithComplaints, h.Meals))
                .OrderByDescending(h => h.Rate).ThenByDescending(h => h.WithComplaints).Take(MaxFoods),
        ];
        List<DiaryHint> fine =
        [
            .. foodHints.Where(h => h.WithComplaints == 0 && h.Meals >= MinFineMeals)
                .OrderByDescending(h => h.Meals).Take(MaxFoods),
        ];
        return new(meals.Count, withComplaints, true, suspects, fine, leftOut, leftOutDays);
    }

    /// <summary>
    /// Foods a free-text meal names: every known canonical name that appears in the text as a
    /// whole word (case ignored). Plain comparison with names already in the collection.
    /// </summary>
    public static IReadOnlyList<DiaryFood> FoodsOfText(string? text, IReadOnlyDictionary<string, FoodLoads> known)
    {
        ArgumentNullException.ThrowIfNull(known);
        var words = (text ?? "").Split([' ', ',', ';', '.', '/', '-', '+', '&', '(', ')'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return
        [
            .. words
                .Select(w => known.TryGetValue(w, out var load) ? new DiaryFood(known.Keys.First(k => string.Equals(k, w, StringComparison.OrdinalIgnoreCase)), load) : null)
                .OfType<DiaryFood>()
                .DistinctBy(f => f.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }
}
