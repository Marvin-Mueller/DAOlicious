using System.Security.Cryptography;
using System.Text;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// A link for whoever cooks for the household (docs/features/host-guide.md). Only the hash of its
/// token is stored; the people are read when the page is opened, so a new allergy shows at once.
/// </summary>
/// <param name="Id">Stable id.</param>
/// <param name="TokenHash">SHA-256 of the link token (base64url).</param>
/// <param name="Day">Day of the meal, the last day the link works (household's local date).</param>
/// <param name="People">Ids of the people the host cooks for.</param>
/// <param name="Checks">How many ingredient lists were checked over this link.</param>
/// <param name="Readings">How many photos, links and whole recipes were read over this link.</param>
public sealed record HostGuideLink(string Id, string TokenHash, DateOnly Day, IReadOnlyList<string> People, int Checks = 0, int Readings = 0)
{
    /// <summary>True until the day of the meal is over.</summary>
    public bool IsOpen(DateOnly today) => Day >= today;
}

/// <summary>
/// The household's host links in <c>host-guides.json</c>. Ending a link deletes it, and past ones go
/// with the next change or start of the app.
/// </summary>
public sealed class HostGuideStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (listed in <c>DataFiles</c>).</summary>
    public const string FileName = "host-guides.json";

    /// <summary>Most links that work at the same time; a further one is refused.</summary>
    public const int MaxLinks = 10;

    /// <summary>How far ahead the meal can be, and so how long a link can live (days).</summary>
    public const int MaxDaysAhead = 60;

    /// <summary>Lists one link can have checked: each starts a process on the one small machine.</summary>
    public const int MaxChecks = 100;

    /// <summary>Photos, links and whole recipes one link can have read: a paid service may read them.</summary>
    public const int MaxReadings = 20;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<HostGuideLink> _file = household.ListFile<HostGuideLink>(FileName);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The links that still work, the next meal first.</summary>
    public IReadOnlyList<HostGuideLink> Open(DateOnly today)
    {
        lock (_gate)
        {
            return [.. Load().Where(l => l.IsOpen(today)).OrderBy(l => l.Day)];
        }
    }

    /// <summary>
    /// Makes a link and returns its clear token, which is never stored. Null without people, for a day
    /// outside today to <see cref="MaxDaysAhead"/>, or when <see cref="MaxLinks"/> are open.
    /// </summary>
    public string? Create(DateOnly day, IReadOnlyList<string> people, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(people);
        if (people.Count == 0 || day < today || day > today.AddDays(MaxDaysAhead))
        {
            return null;
        }

        lock (_gate)
        {
            var open = Load().Where(l => l.IsOpen(today)).ToList();
            if (open.Count >= MaxLinks)
            {
                return null;
            }

            var token = GuestInviteStore.NewSecret();
            open.Add(new HostGuideLink(StoreText.NewId(), GuestInviteStore.Hash(token), day, people));
            _file.Save(open);
            return token;
        }
    }

    /// <summary>The working link behind a token (constant-time compare of the hashes), or null.</summary>
    public HostGuideLink? Find(string? token, DateOnly today)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 64)
        {
            return null;
        }

        var hash = Encoding.ASCII.GetBytes(GuestInviteStore.Hash(token));
        return Open(today).FirstOrDefault(l => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(l.TokenHash), hash));
    }

    /// <summary>Counts one checked list; false when the link has used up <see cref="MaxChecks"/>.</summary>
    public bool TakeCheck(string id) => Take(id, static l => l.Checks < MaxChecks ? l with { Checks = l.Checks + 1 } : null);

    /// <summary>Counts one reading; false when the link has used up <see cref="MaxReadings"/>.</summary>
    public bool TakeReading(string id) => Take(id, static l => l.Readings < MaxReadings ? l with { Readings = l.Readings + 1 } : null);

    private bool Take(string id, Func<HostGuideLink, HostGuideLink?> count)
    {
        lock (_gate)
        {
            var all = Load();
            var at = all.FindIndex(l => l.Id == id);
            if (at < 0 || count(all[at]) is not { } counted)
            {
                return false;
            }

            all[at] = counted;
            _file.Save(all);
            return true;
        }
    }

    /// <summary>Ends a link at once: it is deleted, so nothing can bring it back.</summary>
    public void End(string? id) => RemoveWhere(l => l.Id == id);

    /// <summary>Deletes the links whose meal is over.</summary>
    public void Sweep(DateOnly today) => RemoveWhere(l => !l.IsOpen(today));

    /// <summary>
    /// Deletes the links with someone who is no longer in <paramref name="known"/>: their page is closed
    /// for good, so they must not count towards <see cref="MaxLinks"/>.
    /// </summary>
    public void Forget(IEnumerable<string> known)
    {
        var ids = known.ToHashSet(StringComparer.Ordinal);
        RemoveWhere(l => !l.People.All(ids.Contains));
    }

    private void RemoveWhere(Predicate<HostGuideLink> remove)
    {
        lock (_gate)
        {
            var all = Load();
            if (all.RemoveAll(remove) > 0)
            {
                _file.Save(all);
            }
        }
    }

    private List<HostGuideLink> Load() =>
        [.. _file.Load(l => !string.IsNullOrWhiteSpace(l.Id) && !string.IsNullOrWhiteSpace(l.TokenHash) && l.People is { Count: > 0 }) ?? []];
}
