using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Profiles;

/// <summary>Who the recipes are currently evaluated for ("Today for …").</summary>
/// <param name="Key">Canonical selection key: <see cref="AudienceResolver.AllKey"/>, a group id or comma-separated person ids.</param>
/// <param name="Label">Display text, rendered in the reader's language ("Household", "Luca and Robin", "Everyone together").</param>
/// <param name="People">The selected people in display order; never empty.</param>
/// <param name="GroupId">The saved group this selection corresponds to, if any.</param>
/// <param name="IsEveryone">True when every known person is selected.</param>
public sealed record ActiveAudience(
    string Key,
    TextRef Label,
    IReadOnlyList<PersonProfile> People,
    string? GroupId,
    bool IsEveryone)
{
    /// <summary>Settings of every selected person — input for VerdictRule.</summary>
    public IReadOnlyList<IntoleranceSettings> Settings => [.. People.Select(p => p.Settings)];

    /// <summary>Whether the given person is part of the selection.</summary>
    public bool Includes(string personId) =>
        People.Any(p => string.Equals(p.Id, personId, StringComparison.Ordinal));

    /// <summary>
    /// Extra people at the table who are not a profile ("+ 2 guests"). They count for the
    /// amounts only, never for the verdict: nothing is known about what they tolerate.
    /// </summary>
    public int Guests { get; init; }

    /// <summary>How many eat: the chosen people plus the guests.</summary>
    public int Headcount => People.Count + Guests;

    /// <summary>
    /// Portions eaten (scales the amounts): adults and guests one each, children by their age
    /// band (docs/features/kids.md).
    /// </summary>
    public double Portions => PortionFactors.Default.Sum(People, Guests);

    /// <summary>Whole portions to buy: <see cref="Portions"/> rounded up.</summary>
    public int PortionsToBuy => DAOlicious.Data.Portions.ToBuy(Portions);
}

/// <summary>
/// Resolves who is cooked for from a selection key (cookie or API query value) with
/// <see cref="PartySelection.Resolve"/>, the resolution the native app runs too, and adds
/// the label in the reader's language. The verdict itself stays a pure
/// <see cref="VerdictRule"/> evaluation over the selected people's settings.
/// </summary>
/// <param name="people">The household's people.</param>
/// <param name="groups">The saved groups.</param>
/// <param name="time">The clock.</param>
/// <param name="zone">The household's time zone.</param>
/// <param name="plan">The week plan, which brings people to a day's table; null leaves the day at its fixed start.</param>
/// <param name="cooked">Whom the latest dishes were cooked for.</param>
public sealed class AudienceResolver(
    ProfileStore people, GroupStore groups, TimeProvider time, TimeZoneInfo zone, MealPlanStore? plan = null, CookedStore? cooked = null)
{
    /// <summary>Cookie holding today's selection key (expires at <see cref="ResetHour"/>).</summary>
    public const string CookieName = "dao-fuer";

    /// <summary>Cookie holding today's number of guests (expires with the selection).</summary>
    public const string GuestCookieName = "dao-gaeste";

    /// <summary>Key for "everyone together".</summary>
    public const string AllKey = PartySelection.AllKey;

    /// <summary>Local hour at which a day's selection falls back to the default group.</summary>
    public const int ResetHour = PartySelection.ResetHour;

    /// <summary>All people in display order.</summary>
    public IReadOnlyList<PersonProfile> People => people.GetAll();

    /// <summary>All saved groups in display order.</summary>
    public IReadOnlyList<CookingGroup> Groups => groups.GetAll();

    /// <summary>
    /// Resolves the audience for the current request: today's choice (cookie), otherwise who the
    /// day starts with (<see cref="StartOf"/>). Today's guests are included.
    /// </summary>
    public ActiveAudience Resolve(HttpContext? context) => ForDay(context, KitchenDay()) with { Guests = GuestsOf(context) };

    /// <summary>
    /// Who eats on a day somebody plans: a choice made by hand counts for every day, otherwise the
    /// day's own start, so whoever came along today is not planned in for the whole week.
    /// </summary>
    public ActiveAudience ForDay(HttpContext? context, DateOnly day) =>
        IsChosen(context) ? Chosen(context) : Audience(StartOf(context, day).Party);

    /// <summary>The audience without the guests of a meal, who belong to that meal only; itself when there are none.</summary>
    public ActiveAudience WithoutGuests(ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        List<string> own = [.. audience.People.Where(p => p.Guest is null).Select(p => p.Id)];
        return own.Count == audience.People.Count ? audience : Resolve(string.Join(',', own)) with { Guests = audience.Guests };
    }

    /// <summary>Everybody who eats on one of these days: dishes picked for all of them suit each day's table.</summary>
    public ActiveAudience ForDays(HttpContext? context, IReadOnlyList<DateOnly> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        var parties = days.Select(d => ForDay(context, d)).DistinctBy(a => a.Key).ToList();
        return parties switch
        {
            [] => Resolve(context),
            [var same] => same,
            _ => Resolve(string.Join(',', parties.SelectMany(a => a.People).Select(p => p.Id).Distinct(StringComparer.Ordinal))),
        };
    }

    /// <summary>Who today starts with and why; null once somebody chose by hand.</summary>
    public PartyStart? TodaysStart(HttpContext? context) => IsChosen(context) ? null : StartOf(context, KitchenDay());

    /// <summary>
    /// Whether the plan or the habit brings somebody along within a week. A page kept on the
    /// device then must not open on another day: it would rate for too few people.
    /// </summary>
    public bool ChangesWithTheDay(HttpContext? context) =>
        !IsChosen(context) && Enumerable.Range(0, 8).Any(n => StartOf(context, KitchenDay().AddDays(n)).Joined.Count > 0);

    private ActiveAudience Chosen(HttpContext? context) => Resolve(context?.Request.Cookies[CookieName], Accounts.SignedIn.PersonId(context));

    private PartyStart StartOf(HttpContext? context, DateOnly day) => PartyStart.For(
        day, KitchenDay(), Accounts.SignedIn.PersonId(context), people.GetAll(), groups.GetAll(), plan?.GetAll() ?? [],
        [.. (cooked?.All(time.GetUtcNow()) ?? []).Where(d => d.Party is not null).Select(d => new CookedFor(KitchenDayOf(d.At), d.RecipeId, d.Party!))]);

    /// <summary>Whether somebody chose by hand for today. A choice that names nobody any more (a deleted person) is none.</summary>
    public bool IsChosen(HttpContext? context) =>
        context?.Request.Cookies[CookieName] is { Length: > 0 } key && Named(key).Count > 0;

    /// <summary>The day the kitchen is on: until <see cref="ResetHour"/> it is still yesterday's evening.</summary>
    public DateOnly KitchenDay() => KitchenDayOf(time.GetUtcNow());

    private DateOnly KitchenDayOf(DateTimeOffset at) => DateOnly.FromDateTime(ToLocal(at).AddHours(-ResetHour));

    private static ActiveAudience Audience(PartySelection party) =>
        new(party.Key, PartyText.Label(party), party.People, party.Group?.Id, party.IsEveryone);

    /// <summary>Today's number of guests from the cookie; 0 when none or malformed.</summary>
    public static int GuestsOf(HttpContext? context) =>
        int.TryParse(context?.Request.Cookies[GuestCookieName], NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? Math.Clamp(n, 0, Portions.MaxGuests)
            : 0;

    /// <summary>Guests after a tap on the stepper: "plus" or "minus", within 0..<see cref="Portions.MaxGuests"/>.</summary>
    public static int NextGuests(int current, string? change) => PartySelection.NextGuests(current, change);

    /// <summary>
    /// Resolves the audience for a selection key. Without a valid choice: the default group
    /// (when <paramref name="ownPersonId"/> is in it or unknown), else that person alone, else
    /// everyone together.
    /// </summary>
    public ActiveAudience Resolve(string? key, string? ownPersonId = null) =>
        Audience(PartySelection.Resolve(key, ownPersonId, people.GetAll(), groups.GetAll()));

    /// <summary>The people a stored key still names, for looking back at a past meal; empty when all of them are gone.</summary>
    public IReadOnlyList<PersonProfile> Named(string? key) => PartySelection.Named(key, people.GetAll(), groups.GetAll());

    /// <summary>Selection key after tapping a person: adds or removes them, never empties the selection.</summary>
    public string Toggle(ActiveAudience current, string? personId)
    {
        ArgumentNullException.ThrowIfNull(current);
        return PartySelection.Toggle(current.Key, current.People, personId, people.GetAll());
    }

    /// <summary>Today's date in the household's zone (the week plan's "today").</summary>
    public DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);

    /// <summary>The current local time in the household's zone (markets' "open now").</summary>
    public DateTime LocalNow() => TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime;

    /// <summary>The date of a moment in the household's zone (when a note was written).</summary>
    public DateOnly LocalDate(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime);

    /// <summary>A local wall-clock time of the household's zone as a moment (diary entries); a time skipped by the clock change counts as an hour later.</summary>
    public DateTimeOffset FromLocal(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddHours(1);
        }

        return new DateTimeOffset(unspecified, zone.GetUtcOffset(unspecified));
    }

    /// <summary>A moment as local wall-clock time of the household's zone.</summary>
    public DateTime ToLocal(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, zone).DateTime;

    /// <summary>When a selection made now expires: the next <see cref="ResetHour"/> o'clock local time.</summary>
    public DateTimeOffset NextReset() => PartySelection.NextReset(time.GetUtcNow(), zone);

    /// <summary>
    /// How long "today" stands: until midnight, or until <see cref="NextReset"/> after it. A page
    /// kept on the device is out of date from then on, even when nobody changed anything.
    /// </summary>
    public TimeSpan UntilNextDay()
    {
        var now = time.GetUtcNow();
        var midnight = FromLocal(Today().AddDays(1).ToDateTime(TimeOnly.MinValue));
        var reset = NextReset();
        return (midnight < reset ? midnight : reset) - now;
    }
}

/// <summary>Finds the household's time zone for the nightly reset.</summary>
public static class AudienceZone
{
    /// <summary>Default zone of the household.</summary>
    public const string DefaultId = "Europe/Zurich";

    /// <summary>The configured zone, the default zone, or UTC if neither is installed.</summary>
    public static TimeZoneInfo Find(string? id)
    {
        foreach (var candidate in new[] { id, DefaultId })
        {
            if (!string.IsNullOrWhiteSpace(candidate)
                && TimeZoneInfo.TryFindSystemTimeZoneById(candidate, out var zone))
            {
                return zone;
            }
        }

        return TimeZoneInfo.Utc;
    }
}
