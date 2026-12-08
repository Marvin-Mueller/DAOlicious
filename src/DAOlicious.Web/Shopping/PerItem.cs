namespace DAOlicious.Web.Shopping;

/// <summary>Shared by the household's per-item memories (paid prices, products): one entry to show per item.</summary>
public static class PerItem
{
    /// <summary>Groups <paramref name="entries"/> by item key and keeps the one <paramref name="pick"/> chooses per item.</summary>
    public static IReadOnlyDictionary<string, T> Pick<T>(IEnumerable<T> entries, Func<T, string> item, Func<IEnumerable<T>, T> pick) =>
        entries.GroupBy(item, StringComparer.Ordinal).ToDictionary(g => g.Key, g => pick(g), StringComparer.Ordinal);
}
