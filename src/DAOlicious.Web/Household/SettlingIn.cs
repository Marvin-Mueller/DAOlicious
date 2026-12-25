using System.Text.Json.Serialization;

namespace DAOlicious.Web.Household;

/// <summary>
/// A part of the app that joins a new household later (ADR 0099). Stored by name, so the order
/// here may change. Everything else is there from the first moment.
/// </summary>
public enum SettlingPart
{
    /// <summary>"How are you?" and the diary (<see cref="FeatureArea.Diary"/>).</summary>
    Diary = 0,

    /// <summary>The week plan (<see cref="FeatureArea.WeekPlan"/>).</summary>
    WeekPlan = 1,

    /// <summary>Nutrition values (<see cref="FeatureArea.Nutrition"/>).</summary>
    Nutrition = 2,

    /// <summary>Costs (<see cref="FeatureArea.Budget"/>).</summary>
    Budget = 3,

    /// <summary>"At home" beside the shopping list.</summary>
    Pantry = 4,
}

/// <summary>
/// When a part joins: with its first own entry at the latest, or by itself once the household has
/// cooked <paramref name="Dishes"/> different dishes or <paramref name="Days"/> days have passed.
/// </summary>
/// <param name="Part">The part.</param>
/// <param name="Area">The switchable area it is, or null.</param>
/// <param name="Dishes">Different dishes cooked until it joins by itself; null = only with its first entry.</param>
/// <param name="Days">Days until it joins by itself without any cooking; null = only with its first entry.</param>
public sealed record SettlingRule(SettlingPart Part, FeatureArea? Area, int? Dishes = null, int? Days = null)
{
    /// <summary>
    /// The one list of what waits, in the order of joining. A new feature that is neither the core
    /// nor protection gets its line here (docs/features/feature-areas.md).
    /// </summary>
    public static IReadOnlyList<SettlingRule> All { get; } =
    [
        new(SettlingPart.Diary, FeatureArea.Diary, Dishes: 1, Days: 7),
        new(SettlingPart.WeekPlan, FeatureArea.WeekPlan, Dishes: 3, Days: 14),
        new(SettlingPart.Nutrition, FeatureArea.Nutrition, Dishes: 5, Days: 28),
        new(SettlingPart.Budget, FeatureArea.Budget),
        new(SettlingPart.Pantry, null),
    ];

    /// <summary>The rule of an area, or null when the area is there from the start.</summary>
    public static SettlingRule? Of(FeatureArea area) => All.FirstOrDefault(r => r.Area == area);
}

/// <summary>What a household has done so far, as far as the rules ask for it.</summary>
/// <param name="Dishes">Different dishes cooked.</param>
/// <param name="Used">The parts that hold something of the household's own.</param>
public sealed record SettlingTraces(int Dishes, IReadOnlyCollection<SettlingPart> Used)
{
    /// <summary>Nothing done yet.</summary>
    public static SettlingTraces None { get; } = new(0, []);
}

/// <summary>A part that has joined, or joins on a day to come.</summary>
/// <param name="Part">Name of the <see cref="SettlingPart"/>; unknown names are ignored.</param>
/// <param name="On">The first day it shows.</param>
/// <param name="ByItself">True when the app brought it, false when the household used it or asked for it.</param>
/// <param name="Asked">True when the household moved its switch.</param>
public sealed record JoinedPart(string Part, DateOnly On, bool ByItself = false, bool Asked = false);

/// <summary>
/// A household that is still settling in: since when, and what joins when. Pure rules; kept with
/// the areas in <c>feature-areas.json</c>. A household without this record sees everything.
/// </summary>
/// <param name="Since">The household's first day.</param>
/// <param name="Joined">What has joined so far and, in the stored record, what joins next.</param>
public sealed record SettlingIn(DateOnly Since, IReadOnlyList<JoinedPart> Joined)
{
    /// <summary>What shows on this day: without the parts whose day is still to come.</summary>
    public SettlingIn AsOf(DateOnly day) => Joined.All(j => j.On <= day) ? this : this with { Joined = [.. Joined.Where(j => j.On <= day)] };

    /// <summary>True while the part has not joined yet.</summary>
    public bool Waits(SettlingPart part) => Joined.All(j => j.Part != part.ToString());

    /// <summary>True while the area has not joined yet.</summary>
    public bool Waits(FeatureArea area) => SettlingRule.Of(area) is { } rule && Waits(rule.Part);

    /// <summary>True while something is still to join by itself (then "Show everything" is offered).</summary>
    [JsonIgnore]
    public bool BringsMore => SettlingRule.All.Any(r => (r.Dishes ?? r.Days) is not null && Waits(r.Part));

    /// <summary>The part the app brought on this day, or null.</summary>
    public SettlingPart? NewOn(DateOnly day) =>
        Joined.LastOrDefault(j => j.ByItself && j.On == day) is { } joined && Enum.TryParse<SettlingPart>(joined.Part, out var part) ? part : null;

    /// <summary>With these parts there from today on, because the household uses or wants them; those already there keep their day.</summary>
    public SettlingIn With(IEnumerable<SettlingPart> parts, DateOnly today, bool asked = false)
    {
        var shown = AsOf(today);
        var added = parts.Distinct().Where(shown.Waits).Select(p => new JoinedPart(p.ToString(), today, Asked: asked)).ToList();
        return added.Count == 0
            ? this
            : this with { Joined = [.. Joined.Where(j => added.TrueForAll(a => a.Part != j.Part)), .. added] };
    }

    /// <summary>
    /// Notes what joins: what the household uses, today; what its cooking makes ready, tomorrow at the
    /// earliest; what its days make ready, today. By itself at most one part a day, never on the first
    /// day. So nothing the household does not ask for appears in the middle of a day, whoever looks
    /// and however often this runs. Returns this very record when nothing is new.
    /// </summary>
    public SettlingIn Advance(SettlingTraces traces, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(traces);
        var now = With(traces.Used, today);
        foreach (var rule in SettlingRule.All)
        {
            var byDays = today.DayNumber - Since.DayNumber >= rule.Days;
            if (now.Waits(rule.Part) && (byDays || traces.Dishes >= rule.Dishes))
            {
                var next = now.Joined.Where(j => j.ByItself).Select(j => j.On).DefaultIfEmpty(Since).Max().AddDays(1);
                var ready = byDays ? today : today.AddDays(1);
                now = now with { Joined = [.. now.Joined, new(rule.Part.ToString(), next > ready ? next : ready, ByItself: true)] };
            }
        }

        return now;
    }
}
