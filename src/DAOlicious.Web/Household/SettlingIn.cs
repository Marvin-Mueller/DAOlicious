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

    /// <summary>True once the part joins by itself.</summary>
    public bool IsReady(int dishes, int days) => dishes >= Dishes || days >= Days;
}

/// <summary>What a household has done so far, as far as the rules ask for it.</summary>
/// <param name="Dishes">Different dishes cooked.</param>
/// <param name="Used">The parts that hold something of the household's own.</param>
public sealed record SettlingTraces(int Dishes, IReadOnlyCollection<SettlingPart> Used)
{
    /// <summary>Nothing done yet.</summary>
    public static SettlingTraces None { get; } = new(0, []);
}

/// <summary>A part that has joined.</summary>
/// <param name="Part">Name of the <see cref="SettlingPart"/>; unknown names are ignored.</param>
/// <param name="On">The day it joined.</param>
/// <param name="ByItself">True when the app brought it, false when the household used it or asked for it.</param>
public sealed record JoinedPart(string Part, DateOnly On, bool ByItself = false);

/// <summary>
/// A household that is still settling in: since when, and what has joined. Pure rules; kept with
/// the areas in <c>feature-areas.json</c>. A household without this record sees everything.
/// </summary>
/// <param name="Since">The household's first day.</param>
/// <param name="Joined">What has joined so far.</param>
public sealed record SettlingIn(DateOnly Since, IReadOnlyList<JoinedPart> Joined)
{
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

    /// <summary>With these parts joined; those already there keep their day.</summary>
    public SettlingIn With(IEnumerable<SettlingPart> parts, DateOnly on, bool byItself = false)
    {
        var added = parts.Distinct().Where(Waits).Select(p => new JoinedPart(p.ToString(), on, byItself)).ToList();
        return added.Count == 0 ? this : this with { Joined = [.. Joined, .. added] };
    }

    /// <summary>
    /// What joins when the start page is opened on <paramref name="today"/>: everything the
    /// household already uses, and at most one part a day by itself, never on the first day.
    /// </summary>
    public SettlingIn Advance(SettlingTraces traces, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(traces);
        var now = With(traces.Used, today);
        var last = now.Joined.Where(j => j.ByItself).Select(j => j.On).DefaultIfEmpty(Since).Max();
        var next = today <= last ? null
            : SettlingRule.All.FirstOrDefault(r => now.Waits(r.Part) && r.IsReady(traces.Dishes, today.DayNumber - Since.DayNumber));
        return next is null ? now : now.With([next.Part], today, byItself: true);
    }
}
