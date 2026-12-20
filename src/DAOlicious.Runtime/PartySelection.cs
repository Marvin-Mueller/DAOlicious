using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Who is cooked for after resolving a "Today for" key (ADR 0006): the same resolution on the
/// server and on the device (ADR 0072), so a party rates the same everywhere.
/// </summary>
/// <param name="Key">Canonical key: <see cref="AllKey"/>, a group id or comma-separated person ids.</param>
/// <param name="People">The selected people in display order; never empty when the household has people.</param>
/// <param name="Group">The saved group the selection is shown as, if any.</param>
/// <param name="IsEveryone">True when every person of the household (guests aside) is selected.</param>
/// <param name="HouseholdSize">How many of the household's own people there are (guests aside).</param>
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

        // Guests of one meal (docs/features/guests.md) count only where they are named:
        // "everyone" and the fallbacks mean the household's own people.
        var household = people.Where(p => p.Guest is null).ToList();
        var tokens = (key ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var chosenGroup = tokens.Length == 1 ? groups.FirstOrDefault(g => g.Id == tokens[0]) : null;

        var selectedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            if (token == AllKey)
            {
                selectedIds.UnionWith(household.Select(p => p.Id));
            }
            else if (groups.FirstOrDefault(g => g.Id == token) is { } group)
            {
                selectedIds.UnionWith(group.MemberIds);
            }
            else
            {
                _ = selectedIds.Add(token);
            }
        }

        var selected = people.Where(p => selectedIds.Contains(p.Id)).ToList();
        var me = people.FirstOrDefault(p => p.Id == ownPersonId);
        if (selected.Count == 0
            && groups.FirstOrDefault(g => g.IsDefault) is { } fallback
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

        return Build(selected, household, groups, chosenGroup, tokens);
    }

    private static PartySelection Build(
        List<PersonProfile> selected,
        List<PersonProfile> household,
        IReadOnlyList<CookingGroup> groups,
        CookingGroup? chosenGroup,
        string[] tokens)
    {
        var ids = selected.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var isEveryone = ids.SetEquals(household.Select(p => p.Id));

        // A selection that equals a saved group is shown under the group's name (default first).
        var group = chosenGroup ?? groups
            .OrderByDescending(g => g.IsDefault)
            .FirstOrDefault(g => ids.SetEquals(g.MemberIds.Where(m => household.Any(p => p.Id == m))));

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
