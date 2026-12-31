using System.Text.Json;

namespace DAOlicious.Web.History;

/// <summary>A store whose rows the history can compare and set back one by one.</summary>
public interface IHistoryRows
{
    /// <summary>Name in the history file; never renamed.</summary>
    string Name { get; }

    /// <summary>
    /// Nobody sees these rows: they are taken back along with an entry, but never decide whether it can
    /// be undone and are never named as kept.
    /// </summary>
    bool IsQuiet { get; }

    /// <summary>The rows now, for <see cref="Since"/>.</summary>
    object Snapshot();

    /// <summary>What changed since <paramref name="snapshot"/>.</summary>
    IReadOnlyList<HistoryChange> Since(object snapshot, DateTimeOffset at);

    /// <summary>The rows now, as the history file writes them.</summary>
    IReadOnlyDictionary<string, JsonElement> Current();

    /// <summary>
    /// Sets one row back, without storing it; false when somebody changed it since.
    /// </summary>
    /// <param name="current">The row now; null = it is not there.</param>
    /// <param name="known">What the history expects there.</param>
    /// <param name="target">What should be there instead.</param>
    /// <param name="latest">The row as the history left it last, by whatever entry.</param>
    /// <param name="row">The row to store; null removes it.</param>
    bool TryMove(JsonElement? current, JsonElement? known, JsonElement? target, JsonElement? latest, out JsonElement? row);

    /// <summary>Whether bringing <paramref name="row"/> back would double one of the <paramref name="others"/>.</summary>
    bool IsTwice(JsonElement row, IEnumerable<JsonElement> others);

    /// <summary>Stores rows by key; null removes one.</summary>
    void Store(IReadOnlyDictionary<string, JsonElement?> rows);
}

/// <summary>The rows of one household store.</summary>
/// <typeparam name="T">The store's record.</typeparam>
/// <param name="name">Name in the history file.</param>
/// <param name="gate">The store's lock.</param>
/// <param name="load">Reads all rows; called under the lock.</param>
/// <param name="keyOf">Key of a row, unique in the store.</param>
/// <param name="save">Replaces all rows; called under the lock.</param>
/// <param name="same">Whether a row still is what the history knows; null = equal in every field.</param>
/// <param name="shift">
/// For rows that several entries change one after the other: takes only the difference between two
/// states out of the current row. Returns false when that is not possible. Null = the row must be as left.
/// </param>
/// <param name="twice">Whether a row brought back would double one that came meanwhile; null = never.</param>
internal sealed class HistoryRows<T>(
    string name,
    Lock gate,
    Func<IReadOnlyList<T>> load,
    Func<T, string> keyOf,
    Action<IReadOnlyList<T>> save,
    Func<T, T, bool>? same = null,
    HistoryRows<T>.Shift? shift = null,
    Func<T, IEnumerable<T>, bool>? twice = null) : IHistoryRows
    where T : class
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Applies the step from one state to another to the current row.</summary>
    internal delegate bool Shift(T? current, T? from, T? to, out T? row);

    public string Name => name;

    public bool IsQuiet { get; init; }

    public object Snapshot() => ByKey(Read());

    public IReadOnlyList<HistoryChange> Since(object snapshot, DateTimeOffset at)
    {
        var before = (Dictionary<string, T>)snapshot;
        var after = ByKey(Read());
        return [.. before.Keys.Union(after.Keys, StringComparer.Ordinal)
            .Select(key => (Key: key, Before: before.GetValueOrDefault(key), After: after.GetValueOrDefault(key)))
            .Where(r => !ReferenceEquals(r.Before, r.After))
            .Select(r => new HistoryChange(name, r.Key, ToJson(r.Before), ToJson(r.After), at))
            .Where(c => !Equal(c.Before, c.After))];
    }

    public IReadOnlyDictionary<string, JsonElement> Current() =>
        ByKey(Read()).ToDictionary(r => r.Key, r => JsonSerializer.SerializeToElement(r.Value, Json), StringComparer.Ordinal);

    public bool TryMove(JsonElement? current, JsonElement? known, JsonElement? target, JsonElement? latest, out JsonElement? row)
    {
        if (Matches(FromJson(current), FromJson(known)))
        {
            row = target;
            return true;
        }

        if (shift is not null && Matches(FromJson(current), FromJson(latest)) && shift(FromJson(current), FromJson(known), FromJson(target), out var shifted))
        {
            row = ToJson(shifted);
            return true;
        }

        row = null;
        return false;
    }

    public bool IsTwice(JsonElement row, IEnumerable<JsonElement> others) =>
        twice is not null && FromJson(row) is { } back && twice(back, others.Select(o => FromJson(o)).OfType<T>());

    public void Store(IReadOnlyDictionary<string, JsonElement?> rows)
    {
        lock (gate)
        {
            var all = load();
            var there = all.Select(keyOf).ToHashSet(StringComparer.Ordinal);
            save([.. all.Select(r => rows.TryGetValue(keyOf(r), out var row) ? FromJson(row) : r).OfType<T>(),
                .. rows.Where(r => !there.Contains(r.Key)).Select(r => FromJson(r.Value)).OfType<T>()]);
        }
    }

    private IReadOnlyList<T> Read()
    {
        lock (gate)
        {
            return load();
        }
    }

    private bool Matches(T? current, T? known) =>
        current is null || known is null
            ? current is null && known is null
            : same?.Invoke(current, known) ?? Equal(ToJson(current), ToJson(known));

    private Dictionary<string, T> ByKey(IReadOnlyList<T> rows) =>
        rows.GroupBy(keyOf, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);

    private static bool Equal(JsonElement? a, JsonElement? b) =>
        a is { } x && b is { } y ? JsonElement.DeepEquals(x, y) : a is null && b is null;

    private static JsonElement? ToJson(T? row) => row is null ? null : JsonSerializer.SerializeToElement(row, Json);

    private static T? FromJson(JsonElement? row) => row is { ValueKind: JsonValueKind.Object } json ? json.Deserialize<T>(Json) : null;
}
