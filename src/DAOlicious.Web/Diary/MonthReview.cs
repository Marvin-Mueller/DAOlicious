using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>
/// One person's month in plain counts (docs/features/monthly-review.md): what the week plan says was cooked for them,
/// what they tried and how they tolerated it, new favourites of the household, and what they
/// wrote into the diary. Counts only, no score, no comparison, no inference.
/// </summary>
/// <param name="Month">First day of the month.</param>
/// <param name="Cooked">Planned dishes on past days of the month whose party included the person; leftovers once.</param>
/// <param name="NewTried">Recipes the person answered "Tolerated it?" for in the month and had not logged before it.</param>
/// <param name="NewFavorites">Recipes the household marked as favourite in the month.</param>
/// <param name="Tolerated">Titles of recipes answered "tolerated" in the month, in title order.</param>
/// <param name="NotTolerated">Titles of recipes answered "not tolerated" in the month, in title order.</param>
/// <param name="Meals">Meals the person logged in the month.</param>
/// <param name="FromCollection">Of those, meals logged from the recipe collection.</param>
/// <param name="Complaints">Complaint entries in the month, counted like the doctor report.</param>
/// <param name="Marks">Days of the month the person marked, per mark (docs/features/day-marks.md); never shared.</param>
public sealed record MonthSummary(
    DateOnly Month,
    int Cooked,
    int NewTried,
    int NewFavorites,
    IReadOnlyList<string> Tolerated,
    IReadOnlyList<string> NotTolerated,
    int Meals,
    int FromCollection,
    int Complaints,
    IReadOnlyList<(DayFactors Factor, int Days)>? Marks = null)
{
    /// <summary>Days of the month the person marked, per mark, in display order.</summary>
    public IReadOnlyList<(DayFactors Factor, int Days)> Marks { get; init; } = Marks ?? [];

    /// <summary>Whether nothing at all is stored for the month.</summary>
    public bool IsEmpty =>
        Cooked == 0 && NewTried == 0 && NewFavorites == 0 && Tolerated.Count == 0 && NotTolerated.Count == 0
        && Meals == 0 && Complaints == 0 && Marks.Count == 0;

    /// <summary>What may leave the phone as an image: never complaints or "not tolerated" (health data).</summary>
    public MonthShare Share => new(Month, Cooked, NewTried, NewFavorites, Tolerated);
}

/// <summary>The shareable part of a <see cref="MonthSummary"/> (docs/features/monthly-review.md, decision 4).</summary>
public sealed record MonthShare(DateOnly Month, int Cooked, int NewTried, int NewFavorites, IReadOnlyList<string> Tolerated);

/// <summary>The stored data a month is counted from; everything already read from the household files.</summary>
/// <param name="Plan">The week plan entries (<c>meal-plan.json</c>).</param>
/// <param name="Includes">Whether a plan entry's party key includes the person (resolved as today, ADR 0006).</param>
/// <param name="Extras">The household's recipe extras by recipe id.</param>
/// <param name="Diary">The person's diary entries.</param>
/// <param name="LocalDate">Day of a moment in the household's time zone.</param>
/// <param name="Title">Current title of a recipe; null when it is gone.</param>
public sealed record MonthSources(
    IReadOnlyList<PlannedMeal> Plan,
    Func<string, bool> Includes,
    IReadOnlyDictionary<string, RecipeExtras> Extras,
    IReadOnlyList<DiaryEntry> Diary,
    Func<DateTimeOffset, DateOnly> LocalDate,
    Func<string, string?> Title);

/// <summary>Counts a person's month from stored data (docs/features/monthly-review.md). Pure: no I/O, no clock.</summary>
public static class MonthReview
{
    /// <summary>How many titles a group shows before "and n more".</summary>
    public const int ShownTitles = 5;

    /// <summary>Format of the month in the page address (<c>?month=2026-11</c>).</summary>
    public const string QueryFormat = "yyyy-MM";

    /// <summary>The first day of the month <paramref name="day"/> lies in.</summary>
    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>The month of a page address value, or null when it is missing or malformed.</summary>
    public static DateOnly? Parse(string? value) =>
        DateOnly.TryParseExact(value, QueryFormat, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var month)
            ? MonthOf(month)
            : null;

    /// <summary>The month as a page address value.</summary>
    public static string Format(DateOnly month) => month.ToString(QueryFormat, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Counts the month starting at <paramref name="month"/> for one person; days from <paramref name="today"/> on do not count as cooked.</summary>
    public static MonthSummary For(string personId, DateOnly month, DateOnly today, MonthSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var from = MonthOf(month);
        var to = from.AddMonths(1);
        bool InMonth(DateOnly day)
        {
            return day >= from && day < to;
        }

        var leftovers = CookOnce.CookedIn(sources.Plan);
        var cooked = sources.Plan.Count(m =>
            InMonth(m.Day) && m.Day < today && !leftovers.ContainsKey(m.Id) && sources.Includes(m.AudienceKey));

        var logged = sources.Diary.Where(e => e.PersonId == personId).ToList();
        var meals = logged.Where(e => e.Kind == DiaryKind.Meal && InMonth(sources.LocalDate(e.At))).ToList();
        var complaints = logged.Count(e => e.Kind == DiaryKind.Complaint && InMonth(sources.LocalDate(e.At)));
        var marks = DiaryDays.Counts(DiaryDays.Marked(logged, sources.LocalDate).Where(m => InMonth(m.Key)).ToDictionary());
        var eatenBefore = logged
            .Where(e => e.Kind == DiaryKind.Meal && e.RecipeId is not null && sources.LocalDate(e.At) < from)
            .Select(e => e.RecipeId!)
            .ToHashSet(StringComparer.Ordinal);

        var answers = sources.Extras.Values
            .Where(e => e.DeletedAt is null)
            .SelectMany(e => (e.Tried ?? []).Where(t => t.PersonId == personId && InMonth(t.On)).Select(t => (e.RecipeId, Answer: t)))
            .Select(a => (a.RecipeId, a.Answer, Title: sources.Title(a.RecipeId)))
            .Where(a => a.Title is not null)
            .ToList();

        var newFavorites = sources.Extras.Values.Count(e =>
            e.Favorite && e.DeletedAt is null && e.FavoriteSince is { } since && InMonth(since));

        return new MonthSummary(
            from,
            cooked,
            answers.Count(a => !eatenBefore.Contains(a.RecipeId)),
            newFavorites,
            Titles(answers.Where(a => a.Answer is { Tolerated: true, Early: false }).Select(a => a.Title!)),
            Titles(answers.Where(a => !a.Answer.Tolerated).Select(a => a.Title!)),
            meals.Count,
            meals.Count(m => m.RecipeId is not null),
            complaints,
            marks);
    }

    /// <summary>
    /// The earliest month with something stored for the person (diary, answers, plan, new
    /// favourites); the current month when nothing is. The card's arrows go back to it.
    /// </summary>
    public static DateOnly Earliest(string personId, DateOnly today, MonthSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        IEnumerable<DateOnly> days =
        [
            .. sources.Diary.Where(e => e.PersonId == personId).Select(e => sources.LocalDate(e.At)),
            .. sources.Extras.Values.SelectMany(e => e.Tried ?? []).Where(t => t.PersonId == personId).Select(t => t.On),
            .. sources.Plan.Where(m => sources.Includes(m.AudienceKey)).Select(m => m.Day),
            .. sources.Extras.Values.Select(e => e.FavoriteSince).OfType<DateOnly>(),
        ];
        var first = days.Where(d => d <= today).DefaultIfEmpty(today).Min();
        return MonthOf(first);
    }

    /// <summary>
    /// Which month the card shows: the asked month within the earliest and the current month;
    /// without one, the month just ended during the first <see cref="AutoDays"/> days of a
    /// month (null otherwise: the card stays closed).
    /// </summary>
    public static DateOnly? Shown(DateOnly? asked, DateOnly earliest, DateOnly today)
    {
        var current = MonthOf(today);
        return asked switch
        {
            { } month when month > current => current,
            { } month => Max(month, earliest),
            null when today.Day <= AutoDays => current.AddMonths(-1),
            null => null,
        };
    }

    /// <summary>Days at the start of a month in which the card shows the month just ended by itself.</summary>
    public const int AutoDays = 7;

    /// <summary>The first <see cref="ShownTitles"/> titles and how many more there are.</summary>
    public static (IReadOnlyList<string> Shown, int More) Cut(IReadOnlyList<string> titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        return ([.. titles.Take(ShownTitles)], Math.Max(0, titles.Count - ShownTitles));
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static List<string> Titles(IEnumerable<string> titles) =>
        [.. titles.Distinct(StringComparer.Ordinal).Order(StringComparer.CurrentCulture)];
}
