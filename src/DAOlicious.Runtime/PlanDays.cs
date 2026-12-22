using System.Globalization;

namespace DAOlicious.Data;

/// <summary>Days and meals of the week plan as addresses and forms write them, and which days can be planned.</summary>
public static class PlanDays
{
    /// <summary>How far ahead a recipe can be planned.</summary>
    public const int Ahead = 28;

    /// <summary>Whether a day can be planned: today up to <see cref="Ahead"/> days ahead.</summary>
    public static bool CanPlan(DateOnly day, DateOnly today) => day >= today && day <= today.AddDays(Ahead);

    /// <summary>ISO form of a day for URLs and form values ("2026-12-08").</summary>
    public static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads a date in ISO form ("2026-12-08"); null when malformed or in the calendar's first or
    /// last year, where the weeks around it cannot be counted.
    /// </summary>
    public static DateOnly? Parse(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            && day.Year > DateOnly.MinValue.Year && day.Year < DateOnly.MaxValue.Year ? day : null;

    /// <summary>Reads a meal by name; null when unknown.</summary>
    public static MealSlot? ParseMeal(string? value) =>
        Enum.TryParse<MealSlot>(value, ignoreCase: false, out var meal) && Enum.IsDefined(meal) && !int.TryParse(value, out _) ? meal : null;
}
