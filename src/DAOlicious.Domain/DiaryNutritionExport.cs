using System.Globalization;
using System.Text;

namespace DAOlicious.Domain;

/// <summary>One logged meal in the nutrition export: when, what and the stored values (null: not counted).</summary>
/// <param name="At">Local time of the meal (the household's zone).</param>
/// <param name="Title">What was eaten.</param>
/// <param name="Nutrition">The snapshot of the eaten serving, or null.</param>
public sealed record NutritionExportMeal(DateTime At, string Title, MealNutrition? Nutrition);

/// <summary>One day in the nutrition export: the sum of its counted meals.</summary>
/// <param name="Day">Local calendar day.</param>
/// <param name="Meals">Meals logged that day.</param>
/// <param name="Counted">Meals with values.</param>
/// <param name="Values">Sum of the meals with values; null when none had any.</param>
public sealed record NutritionExportDay(DateOnly Day, int Meals, int Counted, Nutrients? Values);

/// <summary>
/// The diary's nutrition as rows for a CSV file: per meal and per day, oldest first,
/// for spreadsheets and other tracking apps. Pure: it only reads the snapshots stored on the
/// meals (ADR 0031, point 8), never a recipe. Numbers use a dot as decimal separator and the
/// file a comma as field separator (RFC 4180), so every app reads it the same way.
/// </summary>
public static class DiaryNutritionExport
{
    /// <summary>Columns of the meal file: date, time, meal, the eight values, rough estimate (1/0, empty without values).</summary>
    public const int MealColumns = 3 + Nutrients.Count + 1;

    /// <summary>Columns of the day file: date, meals, meals with values, the eight values.</summary>
    public const int DayColumns = 3 + Nutrients.Count;

    /// <summary>The meals among <paramref name="entries"/>, oldest first, with or without values.</summary>
    /// <param name="entries">Diary entries of the period.</param>
    /// <param name="toLocal">Local time of a moment (the household's zone).</param>
    public static IReadOnlyList<NutritionExportMeal> Meals(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateTime> toLocal)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(toLocal);
        return [.. entries
            .Where(e => e.Kind == DiaryKind.Meal)
            .OrderBy(e => e.At)
            .Select(e => new NutritionExportMeal(toLocal(e.At), e.Title ?? "", DiaryNutrition.Calculated(e)))];
    }

    /// <summary>Every day with at least one meal, oldest first, with the sum of its counted meals.</summary>
    /// <param name="entries">Diary entries of the period.</param>
    /// <param name="localDate">Local calendar day of a moment (the household's zone).</param>
    public static IReadOnlyList<NutritionExportDay> Days(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        var byDay = entries.Where(e => e.Kind == DiaryKind.Meal).ToLookup(e => localDate(e.At));
        return [.. byDay.OrderBy(day => day.Key).Select(day => Day(day.Key, [.. day]))];
    }

    /// <summary>One day's row: the sum of its counted meals, or no values when none was counted.</summary>
    private static NutritionExportDay Day(DateOnly day, IReadOnlyList<DiaryEntry> meals) =>
        DiaryNutrition.Total(meals) is { } total
            ? new(day, total.Meals, total.Counted, total.Values)
            : new(day, meals.Count, 0, null);

    /// <summary>CSV text of the meals; <paramref name="header"/> names the columns (see <see cref="MealColumns"/>).</summary>
    public static string MealsCsv(IEnumerable<NutritionExportMeal> meals, IReadOnlyList<string> header)
    {
        ArgumentNullException.ThrowIfNull(meals);
        return Csv(header, MealColumns, meals.Select(m => (IReadOnlyList<string>)
        [
            m.At.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            m.At.ToString("HH:mm", CultureInfo.InvariantCulture),
            m.Title,
            .. Values(m.Nutrition?.Values),
            m.Nutrition switch { null => "", { Rough: true } => "1", _ => "0" },
        ]));
    }

    /// <summary>CSV text of the days; <paramref name="header"/> names the columns (see <see cref="DayColumns"/>).</summary>
    public static string DaysCsv(IEnumerable<NutritionExportDay> days, IReadOnlyList<string> header)
    {
        ArgumentNullException.ThrowIfNull(days);
        return Csv(header, DayColumns, days.Select(d => (IReadOnlyList<string>)
        [
            d.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            d.Meals.ToString(CultureInfo.InvariantCulture),
            d.Counted.ToString(CultureInfo.InvariantCulture),
            .. Values(d.Values),
        ]));
    }

    /// <summary>The eight values in contract order (one decimal), or empty fields when not counted.</summary>
    private static IEnumerable<string> Values(Nutrients? values) =>
        values is null
            ? Enumerable.Repeat("", Nutrients.Count)
            : values.ToArray().Take(Nutrients.Count).Select(v => v.ToString("0.#", CultureInfo.InvariantCulture));

    private static string Csv(IReadOnlyList<string> header, int columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(header);
        if (header.Count != columns)
        {
            throw new ArgumentException($"Expected {columns} column names, got {header.Count}.", nameof(header));
        }

        var csv = new StringBuilder();
        foreach (var row in rows.Prepend(header))
        {
            _ = csv.AppendJoin(',', row.Select(Field)).Append("\r\n");
        }

        return csv.ToString();
    }

    /// <summary>
    /// One field: quoted when it holds a comma, quote or line break; a text that a spreadsheet
    /// would read as a formula (starts with =, +, -, @, tab or carriage return, also after leading
    /// spaces) gets a leading apostrophe (OWASP CSV injection). Numbers never reach this guard
    /// with a sign.
    /// </summary>
    public static string Field(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var start = value.AsSpan().TrimStart(' ');
        if (start.Length > 0 && start[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : value;
    }
}
