namespace DAOlicious.Domain;

/// <param name="Dislikes">
/// Ingredients the person does not like (taste, ADR 0006): a second axis next to the traffic light
/// that never changes the verdict (<see cref="TasteRule"/>). null or empty = none.
/// </param>
public sealed record PersonProfile(string Id, string Name, IntoleranceSettings Settings, IReadOnlyList<string>? Dislikes = null)
{
    /// <summary>
    /// Which nutrition score the recipe list shows for this person (ADR 0031, point 9).
    /// Not an intolerance setting: it never touches the verdict.
    /// </summary>
    public ListScore ListScore { get; init; }

    /// <summary>
    /// Age band of the person (docs/plans/kids.md): children eat smaller portions. Only scales
    /// amounts; intolerances and the verdict are the same as for adults.
    /// </summary>
    public AgeGroup AgeGroup { get; init; }

    /// <summary>
    /// How much the person eats compared with others of their age (docs/plans/kids.md, amendment
    /// "Appetite"): scales their portion on top of the age band. Only amounts, never the verdict.
    /// </summary>
    public Appetite Appetite { get; init; }

    /// <summary>
    /// "Mag es mild" (docs/plans/kids.md point 4): lines stamped hot at ingest get a quiet taste note for
    /// this person (<see cref="TasteRule.FindHot"/>). A taste, never part of the verdict.
    /// Null until the switch is saved: then the age band decides (<see cref="LikesMild"/>), so
    /// children stored before the switch existed are covered too.
    /// </summary>
    public bool? Mild { get; init; }

    public bool LikesMild() => Mild ?? MildByDefault(AgeGroup);

    /// <summary>Whether a band starts with "Mag es mild" switched on when it is chosen (1 to 6 years, docs/plans/kids.md).</summary>
    public static bool MildByDefault(AgeGroup group) => group is AgeGroup.Toddler or AgeGroup.Small;

    /// <summary>
    /// Ingredients the learned taste is wrong about, taken back by hand (docs/features/rating.md): they count
    /// for nothing until the person brings them back. Never part of the verdict. null or empty = none.
    /// </summary>
    public IReadOnlyList<string>? NotLearned { get; init; }

    /// <summary>File name of the profile photo; null shows the initial.</summary>
    public string? Photo { get; init; }

    /// <summary>
    /// Set when the person is a guest who answered an invitation for one meal (docs/features/guests.md);
    /// null for the household's own people (and in every older <c>profiles.json</c>).
    /// </summary>
    public GuestVisit? Guest { get; init; }

    /// <summary>
    /// Eats along now and then without belonging to the household (ADR 0006). Counts only where they
    /// are named. A default group, if there is one, says who is in the household and who is not.
    /// </summary>
    public bool Visitor { get; init; }

    /// <summary>
    /// Who "everyone" means (ADR 0006): neither visitors nor guests of one meal. With nobody else
    /// left the visitors stand in, so that it never means nobody.
    /// </summary>
    public static IReadOnlyList<PersonProfile> Everyone(IEnumerable<PersonProfile> people)
    {
        List<PersonProfile> stored = [.. people.Where(p => p.Guest is null)];
        return stored.All(p => p.Visitor) ? stored : [.. stored.Where(p => !p.Visitor)];
    }

    /// <summary>True for a guest whose meal day lies before <paramref name="today"/> (and who is not kept).</summary>
    public bool IsPastGuest(DateOnly today) => Guest is { } visit && visit.IsOver(today);
}

/// <summary>
/// Marks a person as a guest of one meal (docs/features/guests.md): they answered an invitation link and
/// are deleted the day after, unless they asked to be kept and the host confirms.
/// </summary>
/// <param name="InviteId">The invitation they answered.</param>
/// <param name="Day">Day of the meal (household's local date).</param>
/// <param name="Keep">The guest asked to be kept for next time; the host decides.</param>
/// <param name="EditHash">SHA-256 of the edit secret in the guest's cookie (base64url).</param>
public sealed record GuestVisit(string InviteId, DateOnly Day, bool Keep = false, string? EditHash = null)
{
    /// <summary>How long a kept guest waits for the host's decision after the meal.</summary>
    public const int KeepDecisionDays = 7;

    /// <summary>
    /// True once the meal day is over. A guest who asked to be kept stays until the host
    /// decides, at most <see cref="KeepDecisionDays"/> days.
    /// </summary>
    public bool IsOver(DateOnly today) => Keep ? Day.AddDays(KeepDecisionDays) < today : Day < today;

    public bool AwaitsKeepDecision(DateOnly today) => Keep && Day < today && !IsOver(today);
}

/// <summary>
/// How much a person eats compared with others of their age (docs/plans/kids.md, amendment "Appetite").
/// <see cref="Normal"/> is the default; the factors are household data (<c>portion-factors.json</c>).
/// </summary>
public enum Appetite
{
    /// <summary>A usual portion for the age band.</summary>
    Normal = 0,

    /// <summary>Eats rather less.</summary>
    Small = 1,

    /// <summary>Eats rather more.</summary>
    Big = 2,
}

/// <summary>
/// Age band of a person (docs/plans/kids.md): the D-A-CH reference value bands for energy, so each band
/// has one published guide value. <see cref="Adult"/> (13 and up) is the default.
/// </summary>
public enum AgeGroup
{
    /// <summary>13 years and older.</summary>
    Adult = 0,

    /// <summary>Child, 10 to 12 years.</summary>
    Older = 1,

    /// <summary>Child, 7 to 9 years.</summary>
    School = 2,

    /// <summary>Child, 4 to 6 years.</summary>
    Small = 3,

    /// <summary>Child, 1 to 3 years.</summary>
    Toddler = 4,
}

/// <summary>The score a person wants in the recipe list (ADR 0031): none by default.</summary>
public enum ListScore
{
    None = 0,

    /// <summary>Nutri-Score letter, computed with the 2023 method.</summary>
    NutriScore = 1,

    /// <summary>Balanced plate: how many of vegetables, protein and starch the dish has.</summary>
    Plate = 2,
}
