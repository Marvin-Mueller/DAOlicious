using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.History;

/// <summary>
/// What the app added or took out lately, in <c>history.json</c> in the household folder
/// (docs/features/history.md). Kept for <see cref="KeepDays"/> days, at most
/// <see cref="MaxEntries"/>; older entries go with the next change. It only remembers:
/// <see cref="HistoryUndo"/> applies.
/// </summary>
public sealed class HistoryStore(HouseholdFolder household)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "history.json";

    /// <summary>Days an entry can be looked up and undone.</summary>
    public const int KeepDays = 30;

    /// <summary>Most entries kept.</summary>
    public const int MaxEntries = 150;

    /// <summary>Most changed rows kept over all entries: a week on the list has dozens, and the file is read with every page of the history.</summary>
    public const int MaxChanges = 2000;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<HistoryEntry> _file = household.ListFile<HistoryEntry>(FileName);

    /// <summary>The entries that still count, newest first.</summary>
    public IReadOnlyList<HistoryEntry> Recent(DateTimeOffset now)
    {
        lock (_gate)
        {
            return Load(now);
        }
    }

    /// <summary>
    /// Remembers an entry. One with a <see cref="HistoryEntry.Group"/> joins the entry of that group,
    /// unless that one was undone meanwhile. Returns what is stored.
    /// </summary>
    public HistoryEntry Add(HistoryEntry entry, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_gate)
        {
            var all = Load(now);
            if (entry.Group is { } group && all.Find(e => e.Group == group && !e.IsUndone) is { } open)
            {
                _ = all.Remove(open);
                entry = open with { At = entry.At, Changes = [.. open.Changes, .. entry.Changes], Title = entry.Title ?? open.Title, Move = null, Bought = [.. open.Bought ?? [], .. entry.Bought ?? []] };
            }

            var rows = 0;
            _file.Save([.. all.Prepend(entry).OrderByDescending(e => e.At).Take(MaxEntries).TakeWhile(e => (rows += e.Changes.Count) <= MaxChanges || e == entry)]);
            return entry;
        }
    }

    /// <summary>Remembers that an entry was undone or put back.</summary>
    public void SetMove(string id, HistoryMove move, DateTimeOffset now)
    {
        lock (_gate)
        {
            _file.Save([.. Load(now).Select(e => e.Id == id ? e with { Move = move } : e)]);
        }
    }

    /// <summary>Replaces what an entry taught about regular purchases, after they were noted anew.</summary>
    public void SetBought(string id, IReadOnlyList<Shopping.BoughtItem> bought, DateTimeOffset now)
    {
        lock (_gate)
        {
            _file.Save([.. Load(now).Select(e => e.Id == id ? e with { Bought = bought } : e)]);
        }
    }

    /// <summary>Forgets what belongs to a deleted person.</summary>
    public void RemovePerson(string? personId, DateTimeOffset now)
    {
        lock (_gate)
        {
            var all = Load(now);
            if (all.Exists(e => e.PersonId is not null && e.PersonId == personId))
            {
                _file.Save([.. all.Where(e => e.PersonId != personId)]);
            }
        }
    }

    private List<HistoryEntry> Load(DateTimeOffset now) =>
        [.. (_file.Load(e => e is { Id.Length: > 0, Changes: not null }) ?? []).Where(e => e.At > now.AddDays(-KeepDays))];
}
