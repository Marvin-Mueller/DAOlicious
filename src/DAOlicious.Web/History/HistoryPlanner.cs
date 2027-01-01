using System.Text.Json;

namespace DAOlicious.Web.History;

/// <summary>What an undo, or putting an undone entry back, would do now.</summary>
/// <param name="Rows">Per row it can move: as it is now and as it would be.</param>
/// <param name="Kept">Names of the rows somebody changed since; they stay as they are.</param>
internal sealed record HistoryPlan(IReadOnlyList<HistoryChange> Rows, IReadOnlyList<string> Kept);

/// <summary>
/// Works out the reverse of an entry against the rows as they are now, without storing anything.
/// A row moves only when it still is as the history left it, or when the store can take out just
/// this entry's part of it (amounts in the pantry). Everything else stays.
/// </summary>
internal sealed class HistoryPlanner(IReadOnlyList<IHistoryRows> stores, IReadOnlyList<HistoryEntry> entries)
{
    private readonly Dictionary<string, IHistoryRows> _stores = stores.ToDictionary(s => s.Name, StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyDictionary<string, JsonElement>> _current = [with(StringComparer.Ordinal)];
    private readonly Lazy<Dictionary<(string Store, string Key), JsonElement?>> _latest = new(() => Latest(entries));

    /// <summary>Plans the undo of an entry, or putting it back when it is undone.</summary>
    public HistoryPlan Plan(HistoryEntry entry, DateTimeOffset now)
    {
        List<HistoryChange> rows = [];
        List<(string Store, string Key, string Name)> kept = [];
        // Putting back reverses the undo itself, so a row comes back as it was right before it.
        var steps = entry.Move is { Undone: true } undo ? undo.Rows : entry.Changes;
        foreach (var group in steps.GroupBy(c => (c.Store, c.Key)))
        {
            if (!_stores.TryGetValue(group.Key.Store, out var store))
            {
                continue;
            }

            var before = Current(store).TryGetValue(group.Key.Key, out var there) ? there : (JsonElement?)null;
            if (TryReverse(store, group.Reverse(), before, _latest.Value.GetValueOrDefault(group.Key), out var after))
            {
                rows.Add(new HistoryChange(store.Name, group.Key.Key, before, after, now));
            }
            else if (!store.IsQuiet)
            {
                kept.Add((store.Name, group.Key.Key, NameOf(group.First())));
            }
        }

        // A food that stays in one place must not come back in the other as well: put away, then half
        // eaten, it is at home and no longer on the list.
        // Rows without a name (an export slip) say nothing about others.
        var stays = kept.Select(k => k.Name).Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _ = rows.RemoveAll(r => r is { Before: null, After: { } row } && ((stays.Contains(NameOf(r)) && !IsQuiet(r)) || IsTwice(entry, r.Store, row)));
        // A left-out line says nothing on its own, a quiet row even less: moving only those would strike the entry through and change nothing anyone sees.
        if (rows.Count > 0 && rows.All(IsUnseen) && !entry.Changes.All(IsUnseen))
        {
            rows.Clear();
        }

        return new HistoryPlan(rows, [.. kept.Select(k => k.Name).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)]);
    }

    private bool IsUnseen(HistoryChange change) => IsLeftOut(change) || IsQuiet(change);

    private bool IsQuiet(HistoryChange change) => _stores.TryGetValue(change.Store, out var store) && store.IsQuiet;

    /// <summary>Whether the row a change is about is there now for people to see, whatever became of it.</summary>
    public bool IsThere(HistoryChange change) => _stores.TryGetValue(change.Store, out var store) && !store.IsQuiet && Current(store).ContainsKey(change.Key);

    /// <summary>Whether the store got the same again meanwhile, by anything but this entry.</summary>
    private bool IsTwice(HistoryEntry entry, string store, JsonElement row)
    {
        var own = entry.Changes.Where(c => c.Store == store).Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
        return _stores[store].IsTwice(row, Current(_stores[store]).Where(r => !own.Contains(r.Key)).Select(r => r.Value));
    }

    /// <summary>The name of the food a row is about.</summary>
    internal static string NameOf(HistoryChange change) =>
        (change.After ?? change.Before) is { ValueKind: JsonValueKind.Object } row
        && (row.TryGetProperty("name", out var name) || row.TryGetProperty("item", out name))
            ? name.GetString() ?? ""
            : "";

    /// <summary>A line kept with its recipe but not bought.</summary>
    internal static bool IsLeftOut(HistoryChange change) =>
        (change.After ?? change.Before) is { ValueKind: JsonValueKind.Object } line
        && line.TryGetProperty("leftOut", out var leftOut) && leftOut.ValueKind == JsonValueKind.True;

    private static bool TryReverse(
        IHistoryRows store, IEnumerable<HistoryChange> newestFirst, JsonElement? current, JsonElement? latest, out JsonElement? row)
    {
        row = current;
        foreach (var change in newestFirst)
        {
            if (!store.TryMove(row, change.After, change.Before, latest, out row))
            {
                return false;
            }

            latest = row;
        }

        return true;
    }

    private IReadOnlyDictionary<string, JsonElement> Current(IHistoryRows store)
    {
        if (!_current.TryGetValue(store.Name, out var rows))
        {
            _current[store.Name] = rows = store.Current();
        }

        return rows;
    }

    private static Dictionary<(string, string), JsonElement?> Latest(IReadOnlyList<HistoryEntry> entries)
    {
        Dictionary<(string, string), JsonElement?> latest = [];
        // Newest first in the file, so reversed: of two changes in the same moment the later one wins.
        foreach (var change in entries.Reverse().SelectMany(e => e.Changes.Concat(e.Move?.Rows ?? [])).OrderBy(c => c.At))
        {
            latest[(change.Store, change.Key)] = change.After;
        }

        return latest;
    }
}
