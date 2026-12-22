using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Planning;

/// <summary>Day and meal names of the week plan in the reader's language (culture data, no own texts per date).</summary>
public static class PlanDates
{
    /// <summary>Name of a meal ("Abendessen").</summary>
    public static string Meal(MealSlot meal, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return meal switch
        {
            MealSlot.Breakfast => t["Plan.Meal.Breakfast"],
            MealSlot.Lunch => t["Plan.Meal.Lunch"],
            MealSlot.Dinner => t["Plan.Meal.Dinner"],
            _ => t["Plan.Meal.Dinner"],
        };
    }

    /// <summary>Full weekday name ("Dienstag", "Tuesday").</summary>
    public static string Weekday(DateOnly day, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var name = texts.Language.Culture.DateTimeFormat.GetDayName(day.DayOfWeek);
        return Capitalize(name, texts.Language.Culture);
    }

    /// <summary>Short weekday name ("Mi", "Wed") for narrow controls.</summary>
    public static string ShortWeekday(DateOnly day, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return Capitalize(t.Language.Culture.DateTimeFormat.GetAbbreviatedDayName(day.DayOfWeek), t.Language.Culture);
    }

    /// <summary>Day and month ("8. Dezember", "8 December").</summary>
    public static string Date(DateOnly day, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return day.ToString("M", texts.Language.Culture);
    }

    /// <summary>
    /// "Heute", "Morgen" or "Mittwoch, 9. Dezember": how a day is offered when planning.
    /// <paramref name="inline"/> gives the form used inside a sentence ("für heute").
    /// </summary>
    public static string Relative(DateOnly day, DateOnly today, Texts t, bool inline = false, bool brief = false)
    {
        ArgumentNullException.ThrowIfNull(t);
        return (day.DayNumber - today.DayNumber) switch
        {
            0 => inline ? t["Plan.Today.Inline"] : t["Plan.Today"],
            1 => inline ? t["Plan.Tomorrow.Inline"] : t["Plan.Tomorrow"],
            _ => t["Plan.DayDate", brief ? ShortWeekday(day, t) : Weekday(day, t), Date(day, t)],
        };
    }

    /// <summary>
    /// A recent day as the pantry says it: "heute", this week by weekday ("Mo"), older by date
    /// ("3. Dez."). Used for "seit …", "offen seit …" and "eingefroren …".
    /// </summary>
    public static string Since(DateOnly day, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return (today.DayNumber - day.DayNumber) switch
        {
            0 => t["Pantry.Today"],
            > 0 and < 7 => ShortWeekday(day, t),
            _ => day.ToString(t.Language.Culture.DateTimeFormat.MonthDayPattern, t.Language.Culture),
        };
    }

    /// <summary>"7.–13. Dezember" style range of a week, built from the two dates.</summary>
    public static string Week(DateOnly weekStart, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return t["Plan.WeekRange", Date(weekStart, t), Date(weekStart.AddDays(6), t)];
    }

    private static string Capitalize(string name, CultureInfo culture) =>
        name.Length == 0 ? name : char.ToUpper(name[0], culture) + name[1..];
}
