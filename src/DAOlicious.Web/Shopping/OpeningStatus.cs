using System.Globalization;

namespace DAOlicious.Web.Shopping;

/// <summary>One opening span of a market on a weekday, as parsed by the ingest.</summary>
/// <param name="Day">Weekday, 0 = Monday … 6 = Sunday.</param>
/// <param name="From">Opening time "HH:mm".</param>
/// <param name="To">Closing time "HH:mm"; "24:00" is midnight, a time not after <paramref name="From"/> runs into the next day.</param>
public sealed record MarketHours(int Day, string From, string To);

/// <summary>What a market's opening hours mean right now.</summary>
public enum OpeningState
{
    /// <summary>Nothing readable: the page shows the raw text.</summary>
    Unknown = 0,

    /// <summary>Open around the clock.</summary>
    AlwaysOpen = 1,

    /// <summary>Open until <see cref="OpeningStatus.At"/>.</summary>
    OpenUntil = 2,

    /// <summary>Open, closes within <see cref="OpeningStatus.ClosingSoonMinutes"/> minutes.</summary>
    ClosingSoon = 3,

    /// <summary>Closed, opens at <see cref="OpeningStatus.At"/>.</summary>
    Opens = 4,

    /// <summary>Closed and no opening in the coming week.</summary>
    Closed = 5,
}

/// <summary>
/// The open/closed status of a market at a local time: a plain comparison of the intervals
/// the ingest stored (no parsing, no network).
/// </summary>
/// <param name="State">What it means.</param>
/// <param name="At">Local time it closes or opens (for <see cref="OpeningState.OpenUntil"/>, <see cref="OpeningState.ClosingSoon"/>, <see cref="OpeningState.Opens"/>).</param>
/// <param name="Now">The local time the status was computed for.</param>
public sealed record OpeningStatus(OpeningState State, DateTime At = default, DateTime Now = default)
{
    /// <summary>Whether somebody can shop there right now.</summary>
    public bool IsOpen => State is OpeningState.AlwaysOpen or OpeningState.OpenUntil or OpeningState.ClosingSoon;

    /// <summary>Below this many minutes before closing, the status says so.</summary>
    public const int ClosingSoonMinutes = 30;

    private static readonly OpeningStatus UnknownStatus = new(OpeningState.Unknown);

    /// <summary>Minutes until closing (for <see cref="OpeningState.ClosingSoon"/>), at least 1.</summary>
    public int MinutesLeft => Math.Max(1, (int)Math.Ceiling((At - Now).TotalMinutes));

    /// <summary>Whether it closes within 24 hours (then the time alone is clear, also past midnight).</summary>
    public bool ClosesWithinADay => (At - Now).TotalHours < 24;

    /// <summary>Days from today to the opening (0 today, 1 tomorrow, …).</summary>
    public int DaysAhead => (At.Date - Now.Date).Days;

    /// <summary>
    /// The status of a market at local time <paramref name="now"/>, public holidays included. Where a
    /// holiday leaves it open, it is unknown; closed now but unclear until when is <see cref="OpeningState.Closed"/>.
    /// </summary>
    public static OpeningStatus Of(Market market, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(market);
        var usual = Of(market.Hours, market.HoursComplete, now);
        if (usual.State is OpeningState.Unknown or OpeningState.AlwaysOpen or OpeningState.Closed)
        {
            return usual;
        }

        var today = PublicHolidays.EffectOn(market, now);
        if (today == HolidayEffect.Doubtful)
        {
            return UnknownStatus;
        }

        var status = Of(market.Hours, market.HoursComplete, now, d => PublicHolidays.EffectOn(market, d) == HolidayEffect.Shut);
        var open = status.State is OpeningState.OpenUntil or OpeningState.ClosingSoon;
        return (open, today, status.State) switch
        {
            (true, HolidayEffect.ShortDay, _) => UnknownStatus,
            (_, _, OpeningState.Opens) when PublicHolidays.EffectOn(market, status.At) == HolidayEffect.Doubtful => new(OpeningState.Closed, Now: now),
            _ => status,
        };
    }

    /// <summary>The status by the weekly hours alone.</summary>
    /// <param name="hours">Stored intervals; empty with <paramref name="complete"/> true means closed all week.</param>
    /// <param name="complete">Whether the ingest could read every rule; otherwise the status is unknown.</param>
    /// <param name="now">Local time in the household's zone.</param>
    /// <param name="shut">Dates on which it stays closed whatever the weekday says.</param>
    public static OpeningStatus Of(IReadOnlyList<MarketHours>? hours, bool complete, DateTime now, Func<DateTime, bool>? shut = null)
    {
        if (!complete || hours is null)
        {
            return UnknownStatus;
        }

        var spans = Spans(hours, now.Date, shut);
        if (spans is null)
        {
            return UnknownStatus;
        }

        if (spans.Count == 0)
        {
            return new(OpeningState.Closed, Now: now);
        }

        foreach (var (start, end) in spans)
        {
            if (start <= now && now < end)
            {
                return (Length: end - start, Left: end - now) switch
                {
                    ({ TotalDays: >= 7 }, _) => new(OpeningState.AlwaysOpen, Now: now),
                    (_, { TotalMinutes: <= ClosingSoonMinutes }) => new(OpeningState.ClosingSoon, end, now),
                    _ => new(OpeningState.OpenUntil, end, now),
                };
            }

            if (start > now)
            {
                return new(OpeningState.Opens, start, now);
            }
        }

        return new(OpeningState.Closed, Now: now);
    }

    /// <summary>
    /// Open spans from yesterday to a week ahead, sorted and merged where they touch (so
    /// "Mo 00:00-24:00" next to "Tu 00:00-24:00" is one span). Null when a time is unreadable.
    /// </summary>
    private static List<(DateTime Start, DateTime End)>? Spans(IReadOnlyList<MarketHours> hours, DateTime today, Func<DateTime, bool>? shut)
    {
        List<(DateTime Start, DateTime End)> spans = [];
        for (var offset = -1; offset <= 8; offset++)
        {
            var date = today.AddDays(offset);
            if (shut?.Invoke(date) == true)
            {
                continue;
            }

            var weekday = ((int)date.DayOfWeek + 6) % 7;
            foreach (var h in hours.Where(h => h.Day == weekday))
            {
                if (Minutes(h.From) is not { } from || Minutes(h.To) is not { } to)
                {
                    return null;
                }

                var start = date.AddMinutes(from);
                var end = date.AddMinutes(to <= from ? to + (24 * 60) : to);
                spans.Add((start, end));
            }
        }

        spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        List<(DateTime Start, DateTime End)> merged = [];
        foreach (var span in spans)
        {
            if (merged.Count > 0 && span.Start <= merged[^1].End)
            {
                merged[^1] = (merged[^1].Start, span.End > merged[^1].End ? span.End : merged[^1].End);
            }
            else
            {
                merged.Add(span);
            }
        }

        return merged;
    }

    private static int? Minutes(string? text) =>
        text is { Length: 5 } && text[2] == ':'
        && int.TryParse(text.AsSpan(0, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var h)
        && int.TryParse(text.AsSpan(3, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var m)
        && m < 60 && (h * 60) + m <= 24 * 60
            ? (h * 60) + m
            : null;
}
