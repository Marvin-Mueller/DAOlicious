using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Reminders;

/// <summary>The words of the today card's thaw and fresh lines, shared by the card and the push.</summary>
public static class ReminderText
{
    /// <summary>At most this many lines in a notification (docs/plans/reminders.md, visual check).</summary>
    public const int MaxLines = 3;

    /// <summary>"morgen" or the plain weekday as it reads inside a sentence ("für Donnerstag", "para el jueves").</summary>
    public static string DayName(DateOnly day, DateOnly today, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return day == today.AddDays(1) ? texts["Plan.Tomorrow.Inline"] : texts.Language.Culture.DateTimeFormat.GetDayName(day.DayOfWeek);
    }

    /// <summary>The thaw line for one entry of <see cref="ReminderLines.Thaw"/>.</summary>
    public static string Thaw(string names, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return texts["Today.Thaw", names];
    }

    /// <summary>The fresh-buying line for one planned day.</summary>
    public static string Fresh(FreshLine line, DateOnly today, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(texts);
        return texts["Today.Fresh", DayName(line.Day, today, texts), string.Join(", ", line.Items)];
    }

    /// <summary>The notification: thaw first (due tonight), then fresh, at most <see cref="MaxLines"/>.</summary>
    public static PushMessage Message(ReminderLines lines, DateOnly today, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(texts);
        var rows = lines.Thaw.Select(t => Thaw(t, texts)).Concat(lines.Fresh.Select(f => Fresh(f, today, texts))).Take(MaxLines);
        return new PushMessage(texts["Reminders.Push.Title"], string.Join('\n', rows), "/");
    }
}
