namespace DAOlicious.Data;

/// <summary>Lines the recipe page leaves out (<see cref="LeftOutLines"/>): named under the list, not bought.</summary>
public static partial class ShoppingList
{
    /// <summary>The entries that are bought: all but the left-out ones.</summary>
    public static IEnumerable<ShoppingEntry> Bought(IEnumerable<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries.Where(e => e.LeftOut is not true);
    }

    /// <summary>
    /// The left-out foods to name, once each. One that is on the list anyway (another dish needs it)
    /// is not named: the note would contradict the list.
    /// </summary>
    public static IReadOnlyList<LeftOutFood> LeftOut(IReadOnlyCollection<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var onList = Bought(entries).Select(e => KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal);
        return [.. entries
            .Where(e => e.LeftOut is true)
            .Select(e => new LeftOutFood(LeftOutKeyOf(e), e.Replaces ?? e.Name))
            .Where(f => !onList.Contains(f.Key))
            .DistinctBy(f => f.Key, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Whether a left-out entry comes back with the food <paramref name="key"/>: the food itself, or its
    /// substitute.
    /// </summary>
    public static bool ComesBackWith(ShoppingEntry entry, string key)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.LeftOut is true && LeftOutKeyOf(entry) == key;
    }

    /// <summary>The key of the food an entry is left out as: a substitute counts as the food it replaces.</summary>
    public static string LeftOutKeyOf(ShoppingEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return KeyOf(entry.Replaces ?? entry.Name);
    }

    /// <summary>
    /// The entries of the line <paramref name="original"/> as left out. A substitute names the food in the
    /// line's own wording here, so both come back together (<see cref="ComesBackWith"/>). It can stand alone:
    /// the page marks every line of a food with the first flag, while a second line's own flag may have a
    /// substitute.
    /// </summary>
    private static IEnumerable<ShoppingEntry> AsLeftOut(ShoppingEntry original, List<ShoppingEntry> line) => line.Select(e => e.Replaces is null
        ? e with { LeftOut = true, NoSubstituteKnown = true }
        : e with { LeftOut = true, Replaces = original.Name });
}

/// <summary>A food the recipes on the list go without.</summary>
/// <param name="Key">Merge key of the name (<see cref="ShoppingList.KeyOf"/>), to put it on the list anyway.</param>
/// <param name="Name">The recipe's own wording.</param>
public sealed record LeftOutFood(string Key, string Name);
