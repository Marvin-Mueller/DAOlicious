namespace DAOlicious.Data;

/// <summary>
/// Store departments of the shopping list (ADR 0024). The ingest sets one per ingredient line
/// and substitute (<c>ingest/daolicious_ingest/departments.json</c>); the runtime only reads the
/// stored key and sorts by the default walking order below, without matching names itself.
/// </summary>
public static class ShoppingDepartments
{
    /// <summary>Key for own entries, unknown ingredients and entries added before departments existed.</summary>
    public const string Other = "other";

    /// <summary>Meat, fish and seafood.</summary>
    public const string MeatAndFish = "meat-fish";

    /// <summary>Form value of "no department picked": the server guesses one from the name.</summary>
    public const string Automatic = "";

    /// <summary>
    /// All keys in the default walking order for a store the household has not walked yet (ADR
    /// 0079): fresh produce at the entrance, shelf goods in the middle, chilled and frozen last so
    /// they stay cold. Same list as <c>order</c> in departments.json.
    /// </summary>
    public static IReadOnlyList<string> Order { get; } =
        ["produce", "bakery", "pantry", "spices", "drinks", MeatAndFish, "dairy", "chilled", "frozen", Other];

    /// <summary>A known key as it is, anything else (null, empty, unknown) as <see cref="Other"/>.</summary>
    public static string Normalize(string? key) =>
        key is not null && Order.Contains(key, StringComparer.Ordinal) ? key : Other;

    /// <summary>
    /// Position in the walking order (unknown keys sort with <see cref="Other"/>).
    /// <paramref name="walkingOrder"/> is the household's own order for a market
    /// (<see cref="Complete"/>); null means the default <see cref="Order"/>.
    /// </summary>
    public static int Rank(string? key, IReadOnlyList<string>? walkingOrder = null)
    {
        var order = walkingOrder is null ? Order : Complete(walkingOrder);
        var index = IndexOf(order, Normalize(key));
        return index >= 0 ? index : order.Count - 1;
    }

    /// <summary>
    /// A stored walking order made whole: known keys once each in the stored order, unknown
    /// keys dropped, departments it does not name (added later) appended in the default order.
    /// Null or empty gives the default <see cref="Order"/>.
    /// </summary>
    public static IReadOnlyList<string> Complete(IEnumerable<string>? walkingOrder)
    {
        List<string> result = [.. (walkingOrder ?? []).Where(k => k is not null && Order.Contains(k, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal)];
        result.AddRange(Order.Where(k => !result.Contains(k, StringComparer.Ordinal)));
        return result;
    }

    /// <summary>
    /// Moves one department a place up (earlier in the walk) or down; the first one cannot move
    /// up, the last one not down, an unknown key changes nothing. Returns the whole new order.
    /// </summary>
    public static IReadOnlyList<string> Move(IEnumerable<string>? walkingOrder, string? key, bool up)
    {
        List<string> order = [.. Complete(walkingOrder)];
        var index = key is null ? -1 : IndexOf(order, key);
        var target = up ? index - 1 : index + 1;
        if (index < 0 || target < 0 || target >= order.Count)
        {
            return order;
        }

        (order[index], order[target]) = (order[target], order[index]);
        return order;
    }

    /// <summary>
    /// Puts one department at a place of the walk (0 = first; past the end = last), the others
    /// close up; an unknown key changes nothing. Returns the whole new order.
    /// </summary>
    public static IReadOnlyList<string> MoveTo(IEnumerable<string>? walkingOrder, string? key, int place)
    {
        List<string> order = [.. Complete(walkingOrder)];
        if (key is not null && order.Remove(key))
        {
            order.Insert(Math.Clamp(place, 0, order.Count), key);
        }

        return order;
    }

    /// <summary>
    /// Plain guess of the department of an own entry ("Bio-Tomaten" -> produce) from the
    /// departments the ingest stored for ingredient names (<paramref name="known"/>: name ->
    /// key). A word of the entry that equals a known name, or starts with one of at least four
    /// letters (plural, compounds), counts; the longest name wins. No knowledge base, no
    /// scoring: only stored names. <see cref="Other"/> when nothing matches.
    /// </summary>
    public static string Guess(string? name, IReadOnlyDictionary<string, string> known)
    {
        ArgumentNullException.ThrowIfNull(known);
        if (string.IsNullOrWhiteSpace(name) || known.Count == 0)
        {
            return Other;
        }

        if (known.TryGetValue(name.Trim(), out var exact))
        {
            return Normalize(exact);
        }

        var words = name.Split([' ', '-', ',', '/', '(', ')'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var best = known
            .Where(k => k.Key.Length >= MinGuessLength && Normalize(k.Value) != Other
                && words.Any(w => w.StartsWith(k.Key, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(k => k.Key.Length)
            .ThenBy(k => k.Key, StringComparer.Ordinal)
            .Select(k => k.Value)
            .FirstOrDefault();
        return Normalize(best);
    }

    /// <summary>Shortest stored name a word may start with ("Ei" would match "Eis").</summary>
    private const int MinGuessLength = 4;

    /// <summary>Whether a walking order is the default one (nothing to show or to reset).</summary>
    public static bool IsDefault(IEnumerable<string>? walkingOrder) =>
        Complete(walkingOrder).SequenceEqual(Order, StringComparer.Ordinal);

    private static int IndexOf(IReadOnlyList<string> order, string key)
    {
        for (var i = 0; i < order.Count; i++)
        {
            if (string.Equals(order[i], key, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
