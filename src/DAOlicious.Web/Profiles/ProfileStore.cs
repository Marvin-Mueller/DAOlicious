using DAOlicious.Domain;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// Stores the people (intolerance profiles) in a small JSON file next to the recipe DB.
/// This is user configuration, not recipe data: the recipe DB stays read-only at runtime.
/// When the file is missing, a single "Standard" profile (IntoleranceSettings.Default) is used.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
/// <paramref name="today"/> gives the household's date: guests whose meal is over are left out
/// of every read (docs/features/guests.md) and deleted by <see cref="Guests.GuestHost.Sweep"/>; without it nothing is filtered.
public sealed class ProfileStore(string filePath, Lock? gate = null, Func<DateOnly>? today = null, HouseholdStamp? stamp = null)
{
    /// <summary>Id of the built-in fallback profile.</summary>
    public const string DefaultId = "standard";

    /// <summary>Name of the built-in fallback profile until someone names it.</summary>
    public const string DefaultName = "Standard";

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<PersonProfile> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>All profiles in display order; never empty.</summary>
    public IReadOnlyList<PersonProfile> GetAll()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>Finds a profile by id, or null.</summary>
    public PersonProfile? Find(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : GetAll().FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));

    /// <summary>
    /// Creates (empty id) or updates a profile. Returns the stored profile. <paramref name="dislikes"/>
    /// null keeps the stored ones (callers that do not edit tastes, e.g. adding a guest).
    /// </summary>
    /// <param name="listScore">Score in the recipe list; null keeps the stored one.</param>
    /// <param name="ageGroup">Age band (docs/plans/kids.md); null keeps the stored one.</param>
    /// <param name="mild">
    /// "Mag es mild" (docs/plans/kids.md point 4); null keeps the stored one. Choosing a band of 1 to 6 years
    /// clears the stored switch, so the band's default (on, <see cref="PersonProfile.MildByDefault"/>)
    /// applies; afterwards the switch decides.
    /// </param>
    /// <param name="appetite">Eats rather less or more (docs/plans/kids.md, amendment "Appetite"); null keeps the stored one.</param>
    /// <param name="notLearned">What the learned taste is wrong about; null keeps the stored ones.</param>
    public PersonProfile Save(
        string? id, string name, IntoleranceSettings settings, IReadOnlyList<string>? dislikes = null, ListScore? listScore = null,
        AgeGroup? ageGroup = null, bool? mild = null, Appetite? appetite = null, IReadOnlyList<string>? notLearned = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var cleanName = StoreText.CleanName(name);

        lock (_gate)
        {
            var all = Load().ToList();
            var index = string.IsNullOrWhiteSpace(id)
                ? -1
                : all.FindIndex(p => string.Equals(p.Id, id, StringComparison.Ordinal));

            PersonProfile stored;
            if (index >= 0)
            {
                stored = all[index] with
                {
                    Name = cleanName,
                    Settings = settings,
                    Dislikes = dislikes is null ? all[index].Dislikes : NoneAsNull(TasteRule.Clean(dislikes)),
                    ListScore = listScore ?? all[index].ListScore,
                    AgeGroup = ageGroup ?? all[index].AgeGroup,
                    Mild = Mild(all[index].AgeGroup, ageGroup, mild, all[index].Mild),
                    Appetite = appetite ?? all[index].Appetite,
                    NotLearned = notLearned is null ? all[index].NotLearned : NoneAsNull(TasteRule.Clean(notLearned, TasteRule.MaxNotLearned)),
                };
                all[index] = stored;
            }
            else
            {
                stored = new PersonProfile(StoreText.NewId(), cleanName, settings, NoneAsNull(TasteRule.Clean(dislikes)))
                {
                    ListScore = listScore ?? ListScore.None,
                    AgeGroup = ageGroup ?? AgeGroup.Adult,
                    Mild = Mild(AgeGroup.Adult, ageGroup, mild, stored: null),
                    Appetite = appetite ?? Appetite.Normal,
                };
                all.Add(stored);
            }

            _file.Save(all);
            return stored;
        }
    }

    /// <summary>
    /// A band of 1 to 6 years chosen now (it was another before) goes back to the band's default
    /// ("mild" on); otherwise the posted switch, or the stored one (null: the band decides).
    /// </summary>
    private static bool? Mild(AgeGroup before, AgeGroup? after, bool? posted, bool? stored) =>
        after is { } band && PersonProfile.MildByDefault(band) && !PersonProfile.MildByDefault(before) ? null : posted ?? stored;

    /// <summary>
    /// Renames and updates one profile only while <paramref name="when"/> holds for the stored
    /// profiles, checked and written in one step under the lock (no lost update between two
    /// posts). <paramref name="settings"/> gets the stored settings and returns the new ones.
    /// </summary>
    /// <returns>The stored profile, or null when the condition no longer held or the id is unknown.</returns>
    public PersonProfile? SaveIf(
        Func<IReadOnlyList<PersonProfile>, bool> when, string id, string name, Func<IntoleranceSettings, IntoleranceSettings> settings)
    {
        ArgumentNullException.ThrowIfNull(when);
        ArgumentNullException.ThrowIfNull(settings);

        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (!when(all) || index < 0)
            {
                return null;
            }

            var stored = all[index] with { Name = StoreText.CleanName(name), Settings = settings(all[index].Settings) };
            all[index] = stored;
            _file.Save(all);
            return stored;
        }
    }

    /// <summary>
    /// Marks a person as a visitor or as one of the household (<see cref="PersonProfile.Visitor"/>).
    /// The last one of the household stays in it.
    /// </summary>
    public void SetVisitor(string id, bool visitor)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (index < 0
                || all[index].Visitor == visitor
                || (visitor && !all.Any(p => p.Id != id && p.Guest is null && !p.Visitor)))
            {
                return;
            }

            all[index] = all[index] with { Visitor = visitor };
            _file.Save(all);
        }
    }

    /// <summary>Sets or (null) removes a person's photo; false when the person does not exist.</summary>
    public bool SetPhoto(string? id, string? photo)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (index < 0)
            {
                return false;
            }

            all[index] = all[index] with { Photo = photo };
            _file.Save(all);
            return true;
        }
    }

    /// <summary>
    /// Ids of the stored people, or null when the file is missing or unreadable. For deleting what belongs
    /// to people who are gone: <see cref="GetAll"/> answers with the built-in person then, as if everybody had left.
    /// </summary>
    public IReadOnlySet<string>? StoredIds()
    {
        lock (_gate)
        {
            return Stored() is null ? null : Load().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        }
    }

    /// <summary>File names of every stored person's photo.</summary>
    public IReadOnlyCollection<string> Photos()
    {
        lock (_gate)
        {
            return [.. (Stored() ?? []).Select(p => p.Photo).OfType<string>()];
        }
    }

    /// <summary>True when the profile exists and is not the last one (the last one cannot be deleted).</summary>
    public bool CanDelete(string? id)
    {
        lock (_gate)
        {
            var all = Load();
            return all.Count > 1 && all.Any(p => string.Equals(p.Id, id, StringComparison.Ordinal));
        }
    }

    /// <summary>Deletes a profile. The last remaining profile cannot be deleted.</summary>
    /// <returns>true if deleted.</returns>
    public bool Delete(string? id)
    {
        lock (_gate)
        {
            var all = Load().ToList();
            if (all.Count <= 1)
            {
                return false;
            }

            var removed = all.RemoveAll(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (removed == 0)
            {
                return false;
            }

            _file.Save(WithHousehold(all));
            return true;
        }
    }

    /// <summary>
    /// When only visitors are left, they are the household from now on. The mark has to go with it,
    /// or the next person who joins would push them out of "everyone" again.
    /// </summary>
    private static List<PersonProfile> WithHousehold(List<PersonProfile> people) =>
        people.Any(p => p.Guest is null && !p.Visitor) ? people : [.. people.Select(p => p with { Visitor = false })];

    /// <summary>No dislikes are not written at all: profiles.json stays as before for most people.</summary>
    private static IReadOnlyList<string>? NoneAsNull(IReadOnlyList<string> dislikes) => dislikes.Count == 0 ? null : dislikes;

    /// <summary>
    /// Creates or updates a guest of one meal (docs/features/guests.md): <paramref name="id"/> null creates a
    /// new person. Only a stored guest of the same invitation can be updated, never a
    /// household person.
    /// </summary>
    /// <returns>The stored guest, or null when <paramref name="id"/> is not a guest of that invitation.</returns>
    public PersonProfile? SaveGuest(string? id, string name, IntoleranceSettings settings, IReadOnlyList<string> dislikes, GuestVisit visit)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(visit);
        lock (_gate)
        {
            var all = Load();
            var guest = new PersonProfile(id ?? StoreText.NewId(), StoreText.CleanName(name), settings, NoneAsNull(TasteRule.Clean(dislikes)))
            {
                Guest = visit,
            };
            var index = id is null ? -1 : all.FindIndex(p => p.Id == id);
            if (id is not null && (index < 0 || all[index].Guest?.InviteId != visit.InviteId))
            {
                return null;
            }

            if (index >= 0)
            {
                all[index] = guest;
            }
            else
            {
                all.Add(guest);
            }

            _file.Save(all);
            return guest;
        }
    }

    /// <summary>Turns a kept guest into a normal person of the household (the host confirmed).</summary>
    public bool KeepGuest(string? id)
    {
        lock (_gate)
        {
            var all = Load();
            var index = all.FindIndex(p => p.Id == id && p.Guest is not null);
            if (index < 0)
            {
                return false;
            }

            all[index] = all[index] with { Guest = null };
            _file.Save(all);
            return true;
        }
    }

    /// <summary>
    /// Deletes every person matching <paramref name="remove"/>, guests included, but never the
    /// last household person. Returns the removed people.
    /// </summary>
    public IReadOnlyList<PersonProfile> RemoveWhere(Func<PersonProfile, bool> remove)
    {
        ArgumentNullException.ThrowIfNull(remove);
        lock (_gate)
        {
            var stored = Stored();
            if (stored is null)
            {
                return [];
            }

            var removed = stored.Where(remove).Where(p => p.Guest is not null || stored.Count(o => o.Guest is null) > 1).ToList();
            if (removed.Count > 0)
            {
                _file.Save(WithHousehold([.. stored.Except(removed)]));
            }

            return removed;
        }
    }

    /// <summary>Every stored person, past guests included (for the sweep).</summary>
    private List<PersonProfile>? Stored() =>
        _file.Load(p => !string.IsNullOrWhiteSpace(p.Id) && p.Settings is not null)?.ToList();

    private List<PersonProfile> Load()
    {
        var stored = Stored();
        if (stored is null)
        {
            return [new PersonProfile(DefaultId, DefaultName, IntoleranceSettings.Default)];
        }

        // Guests whose meal is over are gone for every reader at once (docs/features/guests.md).
        if (today is not null && stored.Any(p => p.Guest is not null))
        {
            var date = today();
            _ = stored.RemoveAll(p => p.IsPastGuest(date));
        }

        return stored;
    }
}

/// <summary>Shared text helpers for the configuration stores.</summary>
internal static class StoreText
{
    /// <summary>Maximum length of a person or group name.</summary>
    public const int MaxNameLength = 40;

    /// <summary>Trims a name, falls back to "Ohne Namen" and cuts it to <see cref="MaxNameLength"/>.</summary>
    public static string CleanName(string? name)
    {
        var clean = string.IsNullOrWhiteSpace(name) ? "Ohne Namen" : name.Trim();
        return clean.Length > MaxNameLength ? clean[..MaxNameLength] : clean;
    }

    /// <summary>True for an id made on a device: 8 to 64 letters, digits or hyphens.</summary>
    public static bool IsDeviceId(string? id) =>
        id is { Length: >= 8 and <= 64 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

#pragma warning disable CA1308 // lowercase id is intentional (URL/cookie friendly)
    /// <summary>Short random id: URL-, cookie- and comma-safe.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N")[..8].ToLowerInvariant();
#pragma warning restore CA1308
}
