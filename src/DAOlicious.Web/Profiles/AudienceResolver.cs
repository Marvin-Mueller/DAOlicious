using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Profiles;

/// <summary>Who the recipes are currently evaluated for ("Today for …").</summary>
/// <param name="Key">Canonical selection key: <see cref="AudienceResolver.AllKey"/>, a group id or comma-separated person ids.</param>
/// <param name="Label">Display text, rendered in the reader's language ("Household", "Marvin and Robin", "Everyone together").</param>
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
    /// band (docs/plans/kids.md).
    /// </summary>
    public double Portions => PortionFactors.Default.Sum(People, Guests);

    /// <summary>Whole portions to buy: <see cref="Portions"/> rounded up.</summary>
    public int PortionsToBuy => DAOlicious.Data.Portions.ToBuy(Portions);
}

/// <summary>
/// Resolves who is cooked for from a selection key (cookie or API query value).
/// A key is <see cref="AllKey"/>, a group id (<c>g-…</c>) or comma-separated person ids;
/// unknown ids are ignored. Without a valid choice the default group applies, without a
/// default group everyone together (strictest verdict). The verdict itself stays a pure
/// <see cref="VerdictRule"/> evaluation over the selected people's settings.
/// </summary>
public sealed class AudienceResolver(ProfileStore people, GroupStore groups, TimeProvider time, TimeZoneInfo zone)
{
    /// <summary>Cookie holding today's selection key (expires at <see cref="ResetHour"/>).</summary>
    public const string CookieName = "dao-fuer";

    /// <summary>Cookie holding today's number of guests (expires with the selection).</summary>
    public const string GuestCookieName = "dao-gaeste";

    /// <summary>Key for "everyone together".</summary>
    public const string AllKey = "alle";

    /// <summary>Local hour at which a day's selection falls back to the default group.</summary>
    public const int ResetHour = 4;

    /// <summary>All people in display order.</summary>
    public IReadOnlyList<PersonProfile> People => people.GetAll();

    /// <summary>All saved groups in display order.</summary>
    public IReadOnlyList<CookingGroup> Groups => groups.GetAll();

    /// <summary>
    /// Resolves the audience for the current request: today's choice (cookie), otherwise it
    /// starts with the signed-in person (ADR 0015). Today's guests are included.
    /// </summary>
    public ActiveAudience Resolve(HttpContext? context) =>
        Resolve(context?.Request.Cookies[CookieName], Accounts.SignedIn.PersonId(context)) with { Guests = GuestsOf(context) };

    /// <summary>Today's number of guests from the cookie; 0 when none or malformed.</summary>
    public static int GuestsOf(HttpContext? context) =>
        int.TryParse(context?.Request.Cookies[GuestCookieName], NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? Math.Clamp(n, 0, Portions.MaxGuests)
            : 0;

    /// <summary>Guests after a tap on the stepper: "plus" or "minus", within 0..<see cref="Portions.MaxGuests"/>.</summary>
    public static int NextGuests(int current, string? change) => change switch
    {
        "plus" => Math.Min(current + 1, Portions.MaxGuests),
        "minus" => Math.Max(current - 1, 0),
        _ => current,
    };

    /// <summary>
    /// Resolves the audience for a selection key. Without a valid choice: the default group
    /// (when <paramref name="ownPersonId"/> is in it or unknown), else that person alone, else
    /// everyone together.
    /// </summary>
    public ActiveAudience Resolve(string? key, string? ownPersonId = null)
    {
        var all = people.GetAll();
        // Guests of one meal (docs/features/guests.md) count only where they are named: "everyone" and the
        // fallbacks mean the household's own people.
        var household = all.Where(p => p.Guest is null).ToList();
        var allGroups = groups.GetAll();

        var tokens = (key ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var chosenGroup = tokens.Length == 1 ? allGroups.FirstOrDefault(g => g.Id == tokens[0]) : null;

        var selectedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            if (token == AllKey)
            {
                selectedIds.UnionWith(household.Select(p => p.Id));
            }
            else if (allGroups.FirstOrDefault(g => g.Id == token) is { } group)
            {
                selectedIds.UnionWith(group.MemberIds);
            }
            else
            {
                _ = selectedIds.Add(token);
            }
        }

        var selected = all.Where(p => selectedIds.Contains(p.Id)).ToList();
        var me = all.FirstOrDefault(p => p.Id == ownPersonId);
        if (selected.Count == 0
            && allGroups.FirstOrDefault(g => g.IsDefault) is { } fallback
            && (me is null || fallback.MemberIds.Contains(me.Id)))
        {
            chosenGroup = fallback;
            selected = [.. all.Where(p => fallback.MemberIds.Contains(p.Id))];
        }

        if (selected.Count == 0 && me is not null)
        {
            chosenGroup = null;
            selected = [me];
        }

        if (selected.Count == 0)
        {
            chosenGroup = null;
            selected = [.. household];
        }

        return Build(selected, household, allGroups, chosenGroup, tokens);
    }

    /// <summary>Selection key after tapping a person: adds or removes them, never empties the selection.</summary>
    public string Toggle(ActiveAudience current, string? personId)
    {
        ArgumentNullException.ThrowIfNull(current);
        var all = people.GetAll();
        if (!all.Any(p => p.Id == personId))
        {
            return current.Key;
        }

        var ids = current.People.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        if (!ids.Remove(personId!))
        {
            _ = ids.Add(personId!);
        }

        return ids.Count == 0 ? current.Key : string.Join(',', all.Where(p => ids.Contains(p.Id)).Select(p => p.Id));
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
    public DateTimeOffset NextReset()
    {
        var local = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone);
        var reset = local.Date.AddHours(ResetHour);
        if (local.TimeOfDay >= TimeSpan.FromHours(ResetHour))
        {
            reset = reset.AddDays(1);
        }

        return new DateTimeOffset(reset, zone.GetUtcOffset(reset));
    }

    private static ActiveAudience Build(
        List<PersonProfile> selected,
        List<PersonProfile> all,
        IReadOnlyList<CookingGroup> allGroups,
        CookingGroup? chosenGroup,
        string[] tokens)
    {
        var ids = selected.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var isEveryone = ids.SetEquals(all.Select(p => p.Id));

        // A selection that equals a saved group is shown under the group's name (default first).
        var group = chosenGroup ?? allGroups
            .OrderByDescending(g => g.IsDefault)
            .FirstOrDefault(g => ids.SetEquals(g.MemberIds.Where(m => all.Any(p => p.Id == m))));

        var everyoneByChoice = isEveryone && (tokens.Length == 0 || tokens.Contains(AllKey));
        var key = (chosenGroup, everyoneByChoice) switch
        {
            ({ } chosen, _) => chosen.Id,
            (null, true) => AllKey,
            _ => string.Join(',', selected.Select(p => p.Id)),
        };

        var label = (group, isEveryone && all.Count > 1) switch
        {
            ({ } named, _) => TextRef.Raw(named.Name),
            (null, true) => new TextRef("Audience.Everyone"),
            _ => TextRef.List(selected.Select(p => p.Name)),
        };

        return new ActiveAudience(key, label, selected, group?.Id, isEveryone);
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
