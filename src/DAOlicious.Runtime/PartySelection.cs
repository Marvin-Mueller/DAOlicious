using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Who is cooked for after resolving a "Today for" key (ADR 0006): the same resolution on the
/// server and on the device (ADR 0072), so a party rates the same everywhere.
/// </summary>
/// <param name="Key">Canonical key: <see cref="AllKey"/>, a group id or comma-separated person ids.</param>
/// <param name="People">The selected people in display order; never empty when the household has people.</param>
/// <param name="Group">The saved group the selection is shown as, if any.</param>
/// <param name="IsEveryone">True when every person of the household (visitors and guests aside) is selected.</param>
/// <param name="HouseholdSize">How many of the household's own people there are (visitors and guests aside).</param>
public sealed record PartySelection(
    string Key,
    IReadOnlyList<PersonProfile> People,
    CookingGroup? Group,
    bool IsEveryone,
    int HouseholdSize)
{
    /// <summary>Key for "everyone together".</summary>
    public const string AllKey = "alle";

    /// <summary>Settings of every selected person, the input of <see cref="VerdictRule"/>.</summary>
    public IReadOnlyList<IntoleranceSettings> Settings => [.. People.Select(p => p.Settings)];

    /// <summary>
    /// Resolves a selection key. Unknown ids are ignored. Without a valid choice: the default
    /// group (when <paramref name="ownPersonId"/> is in it or unknown), else that person alone,
    /// else everyone together (strictest verdict).
    /// </summary>
    public static PartySelection Resolve(
        string? key,
        string? ownPersonId,
        IReadOnlyList<PersonProfile> people,
        IReadOnlyList<CookingGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(groups);

        // Visitors and guests of one meal (docs/features/guests.md) count only where they are named:
        // "everyone" and the fallbacks mean the household's own people.
        var household = PersonProfile.Everyone(people);
        var tokens = Tokens(key);
        var chosenGroup = tokens.Length == 1 ? groups.FirstOrDefault(g => g.Id == tokens[0]) : null;

        var selected = Named(tokens, people, household, groups);
        var me = people.FirstOrDefault(p => p.Id == ownPersonId);
        if (selected.Count == 0
            && CookingGroup.Household(groups, people) is { } fallback
            && (me is null || fallback.MemberIds.Contains(me.Id)))
        {
            chosenGroup = fallback;
            selected = [.. people.Where(p => fallback.MemberIds.Contains(p.Id))];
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

        return Build(selected, people, household, groups, chosenGroup, tokens);
    }

    /// <summary>
    /// Only the people a key names, without the fallbacks of <see cref="Resolve"/>: nobody when
    /// the person or group no longer exists. For looking back, where a fallback would say that
    /// somebody ate what they did not.
    /// </summary>
    /// <param name="key">A stored selection key.</param>
    /// <param name="people">Everyone in display order.</param>
    /// <param name="groups">The saved groups.</param>
    public static IReadOnlyList<PersonProfile> Named(string? key, IReadOnlyList<PersonProfile> people, IReadOnlyList<CookingGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(groups);
        return Named(Tokens(key), people, PersonProfile.Everyone(people), groups);
    }

    private static string[] Tokens(string? key) =>
        (key ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static List<PersonProfile> Named(
        string[] tokens, IReadOnlyList<PersonProfile> people, IReadOnlyList<PersonProfile> household, IReadOnlyList<CookingGroup> groups)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            if (token == AllKey)
            {
                ids.UnionWith(household.Select(p => p.Id));
            }
            else if (groups.FirstOrDefault(g => g.Id == token) is { } group)
            {
                ids.UnionWith(group.MemberIds);
            }
            else
            {
                _ = ids.Add(token);
            }
        }

        return [.. people.Where(p => ids.Contains(p.Id))];
    }

    /// <summary>Key after tapping a person: adds or removes them, never empties the selection.</summary>
    /// <param name="key">The current key, kept when nothing changes.</param>
    /// <param name="chosen">The people it stands for.</param>
    /// <param name="personId">Who was tapped.</param>
    /// <param name="people">Everyone in display order.</param>
    public static string Toggle(string key, IEnumerable<PersonProfile> chosen, string? personId, IReadOnlyList<PersonProfile> people)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(people);
        if (!people.Any(p => p.Id == personId))
        {
            return key;
        }

        var ids = chosen.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        if (!ids.Remove(personId!))
        {
            _ = ids.Add(personId!);
        }

        return ids.Count == 0 ? key : string.Join(',', people.Where(p => ids.Contains(p.Id)).Select(p => p.Id));
    }

    /// <summary>Guests after a tap on the stepper: "plus" or "minus", within 0..<see cref="Portions.MaxGuests"/>.</summary>
    /// <param name="current">Guests before the tap.</param>
    /// <param name="change">The button's value.</param>
    public static int NextGuests(int current, string? change) => change switch
    {
        "plus" => Math.Min(current + 1, Portions.MaxGuests),
        "minus" => Math.Max(current - 1, 0),
        _ => current,
    };

    /// <summary>Local hour at which a day's selection falls back to the default group.</summary>
    public const int ResetHour = 4;

    /// <summary>When a selection made now expires: the next <see cref="ResetHour"/> o'clock local time.</summary>
    /// <param name="now">The current moment.</param>
    /// <param name="zone">The zone whose clock counts.</param>
    public static DateTimeOffset NextReset(DateTimeOffset now, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var reset = local.Date.AddHours(ResetHour);
        if (local.TimeOfDay >= TimeSpan.FromHours(ResetHour))
        {
            reset = reset.AddDays(1);
        }

        return new DateTimeOffset(reset, zone.GetUtcOffset(reset));
    }

    private static PartySelection Build(
        List<PersonProfile> selected,
        IReadOnlyList<PersonProfile> people,
        IReadOnlyList<PersonProfile> household,
        IReadOnlyList<CookingGroup> groups,
        CookingGroup? chosenGroup,
        string[] tokens)
    {
        var ids = selected.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var isEveryone = ids.SetEquals(household.Select(p => p.Id));

        // A selection that equals a saved group is shown under the group's name (default first).
        var group = chosenGroup ?? groups
            .OrderByDescending(g => g.IsDefault)
            .FirstOrDefault(g => ids.SetEquals(g.MemberIds.Where(m => people.Any(p => p.Guest is null && p.Id == m))));

        var everyoneByChoice = isEveryone && (tokens.Length == 0 || tokens.Contains(AllKey));
        var key = (chosenGroup, everyoneByChoice) switch
        {
            ({ } chosen, _) => chosen.Id,
            (null, true) => AllKey,
            _ => string.Join(',', selected.Select(p => p.Id)),
        };

        return new PartySelection(key, selected, group, isEveryone, household.Count);
    }
}
