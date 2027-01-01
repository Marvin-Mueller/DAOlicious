using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Reminders;

/// <summary>The words of the today card's thaw and fresh lines, shared by the card and the push.</summary>
public static class ReminderText
{
    /// <summary>At most this many lines in a notification (docs/plans/reminders.md, visual check).</summary>
    public const int MaxLines = 3;

    /// <summary>"morgen" or the plain weekday as it reads inside a sentence ("für Donnerstag", "para el jueves").</summary>
    public static string DayName(DateOnly day, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return day == today.AddDays(1) ? t["Plan.Tomorrow.Inline"] : t.Language.Culture.DateTimeFormat.GetDayName(day.DayOfWeek);
    }

    /// <summary>The thaw line for one entry of <see cref="ReminderLines.Thaw"/>.</summary>
    public static string Thaw(string names, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return t["Today.Thaw", names];
    }

    /// <summary>The fresh-buying line for one planned day.</summary>
    public static string Fresh(FreshLine line, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(t);
        return t["Today.Fresh", DayName(line.Day, today, t), string.Join(", ", line.Items)];
    }

    /// <summary>What to take along: when, and the things still missing.</summary>
    public static string Take(TakeLine line, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(t);
        return t["Reminders.Take", TakeAlong.Label(line.Day, today, t), string.Join(", ", line.Items.Except(line.Packed).Select(i => TakeAlong.Name(i, t)))];
    }

    /// <summary>The name of a kind on the settings page and in the settings row.</summary>
    public static string KindName(ReminderKind kind, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return kind switch
        {
            ReminderKind.Fresh => t["Reminders.Kind.Fresh"],
            ReminderKind.Thaw => t["Reminders.Kind.Thaw"],
            ReminderKind.TakeAlong => t["Shopping.Slips.Title"],
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>One example line under a kind's name.</summary>
    public static string KindExample(ReminderKind kind, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return kind switch
        {
            ReminderKind.Fresh => t["Reminders.Kind.Fresh.Example"],
            ReminderKind.Thaw => t["Reminders.Kind.Thaw.Example"],
            ReminderKind.TakeAlong => t["Reminders.Kind.Take.Example"],
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>The notification: what to take along first (without it the way was for nothing), then thaw (due tonight), then fresh, at most <see cref="MaxLines"/>.</summary>
    public static PushMessage Message(ReminderLines lines, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(t);
        IEnumerable<string> take = lines.Take is { } line ? [Take(line, today, t)] : [];
        var rows = take.Concat(lines.Thaw.Select(names => Thaw(names, t))).Concat(lines.Fresh.Select(f => Fresh(f, today, t))).Take(MaxLines);
        return new PushMessage(t["Reminders.Push.Title"], string.Join('\n', rows), "/");
    }
}
