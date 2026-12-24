using DAOlicious.Domain;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// Stores saved groups ("Haushalt" = Luca + Robin) in <c>groups.json</c> next to the
/// profiles. User configuration like <see cref="ProfileStore"/>; an empty or missing file
/// simply means "no groups". At most one group is the default.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class GroupStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<CookingGroup> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>All groups in display order (may be empty).</summary>
    public IReadOnlyList<CookingGroup> GetAll()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>Finds a group by id, or null.</summary>
    public CookingGroup? Find(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : GetAll().FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.Ordinal));

    /// <summary>The default group, or null if none is marked.</summary>
    public CookingGroup? Default => GetAll().FirstOrDefault(g => g.IsDefault);

    /// <summary>
    /// Creates (empty id) or updates a group. Marking it as default clears the flag on
    /// every other group. Member ids are de-duplicated; order follows the input.
    /// </summary>
    public CookingGroup Save(string? id, string name, IEnumerable<string> memberIds, bool isDefault)
    {
        ArgumentNullException.ThrowIfNull(memberIds);
        var members = memberIds
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        lock (_gate)
        {
            var all = Load().ToList();
            var index = string.IsNullOrWhiteSpace(id)
                ? -1
                : all.FindIndex(g => string.Equals(g.Id, id, StringComparison.Ordinal));

            var stored = new CookingGroup(
                index >= 0 ? all[index].Id : CookingGroup.IdPrefix + StoreText.NewId(),
                StoreText.CleanName(name),
                members,
                isDefault);

            if (index >= 0)
            {
                all[index] = stored;
            }
            else
            {
                all.Add(stored);
            }

            if (isDefault)
            {
                all = [.. all.Select(g => g.Id == stored.Id || !g.IsDefault ? g : g with { IsDefault = false })];
            }

            _file.Save(all);
            return stored;
        }
    }

    /// <summary>
    /// Whether <paramref name="personId"/> belongs to the household: the default group, or without
    /// one everybody but the visitors among <paramref name="people"/>.
    /// </summary>
    public bool InHousehold(string personId, IReadOnlyList<PersonProfile> people) =>
        CookingGroup.Household(GetAll(), people) is { } home ? home.MemberIds.Contains(personId) : PersonProfile.Everyone(people).Any(p => p.Id == personId);

    /// <summary>
    /// Puts a person into the default group or takes them out (the switch on their page); it
    /// never ends up empty. Without a default group only <see cref="PersonProfile.Visitor"/> counts.
    /// </summary>
    /// <returns>Whether the person belongs to the household now.</returns>
    public bool SetInHousehold(string personId, bool member, IReadOnlyList<PersonProfile> people)
    {
        if (CookingGroup.Household(GetAll(), people) is not { } home || member == home.MemberIds.Contains(personId))
        {
            return member; // nothing changes, groups.json stays untouched
        }

        List<string> members = member
            ? [.. home.MemberIds, personId]
            : [.. home.MemberIds.Where(id => id != personId)];
        if (!people.Any(p => p.Guest is null && members.Contains(p.Id)))
        {
            return true;
        }

        _ = Save(home.Id, home.Name, members, isDefault: true);
        return member;
    }

    /// <summary>Deletes a group. Returns true if it existed.</summary>
    public bool Delete(string? id)
    {
        lock (_gate)
        {
            var all = Load().ToList();
            if (all.RemoveAll(g => string.Equals(g.Id, id, StringComparison.Ordinal)) == 0)
            {
                return false;
            }

            _file.Save(all);
            return true;
        }
    }

    private List<CookingGroup> Load() =>
        _file.Load(g => g.Id?.StartsWith(CookingGroup.IdPrefix, StringComparison.Ordinal) == true
                        && g.MemberIds is not null)
        ?? [];
}
