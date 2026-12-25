namespace DAOlicious.Web.Household;

/// <summary>
/// What was just removed from a household list, so "Rückgängig" puts the very same entries back
/// (js/remove-undo.js). In memory only: what someone deleted for good must not stay on the disk.
/// The offer is open for seconds, but an undo tapped without a connection arrives later: if the
/// server restarted in between, it fails and the device says "Nicht gespeichert".
/// Not thread-safe: the store calls it under its gate.
/// </summary>
/// <typeparam name="T">The store's entry.</typeparam>
internal sealed class UndoBin<T>(Func<T, string> idOf)
{
    /// <summary>Removals remembered; the oldest go first.</summary>
    private const int Kept = 20;

    private readonly List<(string Key, IReadOnlyList<(int Index, T Item)> Items)> _removed = [];

    /// <summary>Removes the matching entries from <paramref name="all"/> and remembers them under <paramref name="key"/>.</summary>
    public void Remove(List<T> all, string key, Predicate<T> match)
    {
        ArgumentNullException.ThrowIfNull(all);
        ArgumentNullException.ThrowIfNull(match);
        IReadOnlyList<(int, T)> items = [.. all.Index().Where(e => match(e.Item))];
        if (items.Count == 0)
        {
            return; // a repeat must not replace what the first one remembered
        }

        _ = all.RemoveAll(match);
        _ = _removed.RemoveAll(r => r.Key == key);
        _removed.Add((key, items));
        if (_removed.Count > Kept)
        {
            _removed.RemoveAt(0);
        }
    }

    /// <summary>
    /// Puts what was removed under <paramref name="key"/> back in its place. False when nothing
    /// is remembered (any more), or not for whom <paramref name="allowed"/> asks.
    /// </summary>
    public bool Restore(List<T> all, string key, Predicate<T>? allowed = null)
    {
        ArgumentNullException.ThrowIfNull(all);
        var at = _removed.FindIndex(r => r.Key == key && (allowed is null || r.Items.All(i => allowed(i.Item))));
        if (at < 0)
        {
            return false;
        }

        foreach (var (index, item) in _removed[at].Items)
        {
            if (!all.Exists(e => idOf(e) == idOf(item)))
            {
                all.Insert(Math.Min(index, all.Count), item);
            }
        }

        _removed.RemoveAt(at);
        return true;
    }

    /// <summary>Whether <see cref="Restore"/> would find something.</summary>
    public bool Holds(string key, Predicate<T> allowed) => _removed.Exists(r => r.Key == key && r.Items.All(i => allowed(i.Item)));

    /// <summary>Forgets the removed entries that match: they may not come back.</summary>
    public void Forget(Predicate<T> match) => _ = _removed.RemoveAll(r => r.Items.Any(i => match(i.Item)));
}
