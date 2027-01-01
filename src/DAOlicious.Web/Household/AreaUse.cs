using System.Text.Json.Serialization;

namespace DAOlicious.Web.Household;

/// <summary>When a household last used one area.</summary>
/// <param name="Area">Name of the <see cref="FeatureArea"/>; unknown names are ignored.</param>
/// <param name="Last">The last day of use, or null.</param>
/// <param name="Before">The last day of use before <paramref name="Last"/>, or null.</param>
/// <param name="Kept">The household said it wants the area; it is never asked again.</param>
/// <param name="Joined">The day it joined a new household (ADR 0099); null when it was there from the start.</param>
public sealed record AreaUse(string Area, DateOnly? Last = null, DateOnly? Before = null, bool Kept = false, DateOnly? Joined = null);

/// <summary>
/// Which areas a household uses, by day only: nobody's name, no page and no time. Pure rules;
/// <see cref="AreaUseStore"/> keeps it in <c>area-use.json</c>. The use of everybody in the
/// household counts, because the areas are switched for everybody.
/// </summary>
/// <param name="Since">The first day that was noted; nothing is known about the time before.</param>
/// <param name="Areas">The areas used or kept so far.</param>
/// <param name="Seen">The last day anybody opened the app, or null.</param>
/// <param name="Answered">The last day the question was answered: it comes once a day at most, or the next one would stand under the finger.</param>
public sealed record AreaUses(DateOnly Since, IReadOnlyList<AreaUse> Areas, DateOnly? Seen = null, DateOnly? Answered = null)
{
    /// <summary>A longer break than this is time away (holiday, illness) and no sign that an area is not needed.</summary>
    public const int AwayDays = 14;

    /// <summary>Days without any use after which the start page suggests hiding an area.</summary>
    public const int UnusedDays = 60;

    /// <summary>Days without any use after which an area's row on the start page goes below the others.</summary>
    public const int SinkDays = 28;

    /// <summary>
    /// The areas that may be suggested for hiding, in this order. Eating out holds the allergy card, and
    /// what protects is never offered away. Costs and nutrition only show on other pages, so nobody
    /// can tell whether they are used.
    /// </summary>
    [JsonIgnore]
    public static IReadOnlyList<FeatureArea> MayHide { get; } =
        [FeatureArea.Diary, FeatureArea.WeekPlan, FeatureArea.Shopping];

    /// <summary>
    /// As it stands on this day: after time away every day moves on by it, as if the break had not been.
    /// Returns this very record when nothing changes.
    /// </summary>
    public AreaUses AsOf(DateOnly today)
    {
        // Up to yesterday, so that nothing looks used today.
        var away = Seen is { } seen ? today.DayNumber - seen.DayNumber - 1 : 0;
        return away < AwayDays ? this : this with
        {
            Since = Since.AddDays(away),
            Seen = today.AddDays(-1),
            Areas = [.. Areas.Select(a => a with { Last = a.Last?.AddDays(away), Before = a.Before?.AddDays(away), Joined = a.Joined?.AddDays(away) })],
        };
    }

    /// <summary>With somebody there on this day.</summary>
    public AreaUses There(DateOnly today) => Seen >= today ? this : this with { Seen = today };

    /// <summary>With the day each area joined that a new household did not have from the start; a day that is known stays.</summary>
    public AreaUses With(SettlingIn? settling) =>
        (settling?.Joined ?? []).Aggregate(this, (uses, part) =>
            SettlingRule.All.FirstOrDefault(r => r.Part.ToString() == part.Part)?.Area is { } area ? uses.Join(area, part.On) : uses);

    /// <summary>With the area there from this day on, unless its day is known.</summary>
    public AreaUses Join(FeatureArea area, DateOnly day) => Of(area) is { Joined: null } use ? With(use with { Joined = day }) : this;

    /// <summary>With the question answered on this day.</summary>
    public AreaUses Answer(DateOnly today) => this with { Answered = today };

    /// <summary>With the area used on this day. Returns this very record when that was known.</summary>
    public AreaUses Used(FeatureArea area, DateOnly today)
    {
        var use = Of(area);
        return use.Last >= today ? this : With(use with { Last = today, Before = use.Last });
    }

    /// <summary>With the area kept for good.</summary>
    public AreaUses Keep(FeatureArea area) => Of(area) is { Kept: false } use ? With(use with { Kept = true }) : this;

    /// <summary>
    /// True when the area's row belongs below the others. Today's use does not count, so the row
    /// stays where it is all day, also when somebody comes back from the area's page.
    /// </summary>
    public bool Sinks(FeatureArea area, DateOnly today)
    {
        var use = Of(area);
        return Unused(area, use.Last < today ? use.Last : use.Before, today, SinkDays);
    }

    /// <summary>The area to suggest hiding, or null: it shows, was not kept, and nobody has used it for <see cref="UnusedDays"/> days.</summary>
    /// <param name="choice">The household's areas.</param>
    /// <param name="today">The household's today.</param>
    /// <param name="holds">Whether an area holds something recent, wherever in the app it was entered.</param>
    public FeatureArea? Suggest(FeatureAreaChoice choice, DateOnly today, Func<FeatureArea, bool> holds)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(holds);
        return Answered >= today ? null : MayHide.Where(a => choice.Shows(a)
                && Of(a) is { Kept: false } use
                && Unused(a, use.Last, today, UnusedDays)
                && !holds(a))
            .Select(a => (FeatureArea?)a)
            .FirstOrDefault();
    }

    /// <summary>An area that joined later gets the same time from its own first day.</summary>
    private bool Unused(FeatureArea area, DateOnly? last, DateOnly today, int days) =>
        today.DayNumber - new[] { Since, Of(area).Joined ?? Since, last ?? Since }.Max().DayNumber >= days;

    private AreaUse Of(FeatureArea area) => Areas.FirstOrDefault(a => a.Area == area.ToString()) ?? new(area.ToString());

    private AreaUses With(AreaUse use) => this with { Areas = [.. Areas.Where(a => a.Area != use.Area), use] };
}
