namespace DAOlicious.Data;

/// <summary>
/// An item the household always wants at home (docs/features/restock.md point 1). Kept by item
/// key, because the pantry row disappears exactly when the item runs out.
/// </summary>
/// <param name="Key">Merge key of the name (<see cref="ShoppingList.KeyOf"/>), shared with list and pantry.</param>
/// <param name="Name">Display name for the restock line.</param>
/// <param name="Department">Store department (ADR 0024) of the restock line.</param>
/// <param name="Below">Optional "restock below" amount in one unit; null = only when it is used up.</param>
public sealed record Staple(string Key, string Name, string Department, PantryAmount? Below = null);

/// <summary>
/// Restocking rules (docs/features/restock.md points 1 and 3): which staples just crossed into
/// "low" with one pantry change, and the list lines that brings. Here a line comes from a crossing,
/// so a line the household removed stays removed until the next crossing; what is due by the
/// household's own rhythm is worked out by <see cref="BuyingHabits"/>.
/// Pure: no I/O, ids come in as a function.
/// </summary>
public static class Restock
{
    /// <summary>The <see cref="ShoppingEntry.Batch"/> of restock lines.</summary>
    public const string Batch = "restock";

    /// <summary>Most staples a household keeps.</summary>
    public const int MaxStaples = 100;

    /// <summary>
    /// Staples that are low after a change and were not before: the row went away (used up,
    /// taken out after cooking), or its amount in the staple's unit dropped below
    /// <see cref="Staple.Below"/>. An amount in another unit says nothing (never a guess).
    /// </summary>
    public static IReadOnlyList<Staple> Due(IReadOnlyList<Staple> staples, IReadOnlyList<PantryItem> before, IReadOnlyList<PantryItem> after)
    {
        ArgumentNullException.ThrowIfNull(staples);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return [.. staples.Where(s => !IsLow(s, Row(before, s.Key)) && IsLow(s, Row(after, s.Key)))];
    }

    /// <summary>True when the staple counts as low with this pantry row (null = not at home).</summary>
    public static bool IsLow(Staple staple, PantryItem? row)
    {
        ArgumentNullException.ThrowIfNull(staple);
        return row is null
            || (staple.Below is { } below && AmountIn(row, below.Unit) is { } left && left < below.Amount);
    }

    /// <summary>
    /// One list line per due staple whose key has no open line yet (a ticked line does not
    /// count: it is already bought). Lines carry <see cref="Batch"/>, the staple's name and department.
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> Lines(IReadOnlyList<Staple> due, IReadOnlyList<ShoppingEntry> list, Func<string> newId)
    {
        ArgumentNullException.ThrowIfNull(due);
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(newId);
        var open = list.Where(e => !e.Done).Select(e => ShoppingList.KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal);
        return [.. due
            .Where(s => open.Add(s.Key))
            .Select(s => new ShoppingEntry(newId(), s.Name, null, null, null, [], false, null, null, false, Batch: Batch, Department: s.Department))];
    }

    /// <summary>
    /// Marks an item as staple or not (explicit state, so a repeated or queued offline change
    /// never flips it back). On: added, or its name, department and threshold replaced. Off:
    /// removed. Beyond <see cref="MaxStaples"/> nothing is added.
    /// </summary>
    public static IReadOnlyList<Staple> Set(IReadOnlyList<Staple> staples, Staple staple, bool on)
    {
        ArgumentNullException.ThrowIfNull(staples);
        ArgumentNullException.ThrowIfNull(staple);
        var others = staples.Where(s => s.Key != staple.Key).ToList();
        if (!on)
        {
            return others.Count == staples.Count ? staples : others;
        }

        var below = staple.Below is { Amount: > 0 } b ? b : null;
        return others.Count == staples.Count && others.Count >= MaxStaples
            ? staples
            : [.. staples.Select(s => s.Key == staple.Key ? staple with { Below = below } : s),
               .. others.Count == staples.Count ? [staple with { Below = below }] : Array.Empty<Staple>()];
    }

    /// <summary>
    /// "Zu Hause" with the staples that are not at home (docs/features/restock.md point 4): the
    /// pantry's departments (<see cref="Pantry.ByDepartment"/>) plus every department that only
    /// holds an absent staple, each with its absent staples by name at the end. Staples never
    /// count as "at home" anywhere else.
    /// </summary>
    public static IReadOnlyList<(string Department, IReadOnlyList<PantryItem> Items, IReadOnlyList<Staple> Absent)> Shelf(
        IReadOnlyList<PantryItem> pantry, IReadOnlyList<Staple> staples)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(staples);
        var home = pantry.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        var compare = StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("de-CH"), ignoreCase: true);
        var absent = staples.Where(s => !home.Contains(s.Key))
            .GroupBy(s => ShoppingDepartments.Normalize(s.Department))
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Staple>)[.. g.OrderBy(s => s.Name, compare)], StringComparer.Ordinal);
        var groups = Pantry.ByDepartment(pantry).ToDictionary(g => g.Department, g => g.Items, StringComparer.Ordinal);
        return [.. groups.Keys.Union(absent.Keys)
            .OrderBy(d => ShoppingDepartments.Rank(d))
            .Select(d => (d, groups.GetValueOrDefault(d) ?? [], absent.GetValueOrDefault(d) ?? []))];
    }

    private static PantryItem? Row(IReadOnlyList<PantryItem> pantry, string key) => pantry.FirstOrDefault(p => p.Key == key);

    private static double? AmountIn(PantryItem row, string? unit) =>
        row.Amounts.FirstOrDefault(a => string.Equals((a.Unit ?? "").Trim(), (unit ?? "").Trim(), StringComparison.OrdinalIgnoreCase))?.Amount;
}
