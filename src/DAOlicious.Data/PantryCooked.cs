namespace DAOlicious.Data;

/// <summary>
/// What cooking a recipe took out of one pantry row (wish 20b part 2, ADR 0040 point 4).
/// </summary>
/// <param name="Key">Item key of the pantry row.</param>
/// <param name="Name">Display name of the pantry row.</param>
/// <param name="Taken">Amounts taken out automatically (same unit as at home, or g/kg, ml/l).</param>
/// <param name="Left">What stays after taking out; empty with <see cref="Unclear"/> false = all gone.</param>
/// <param name="Unclear">The recipe used some of it in an amount the app cannot take out
/// (no amount, another unit, or nothing known at home): the cooked sheet asks instead.</param>
public sealed record PantryUse(
    string Key,
    string Name,
    IReadOnlyList<PantryAmount> Taken,
    IReadOnlyList<PantryAmount> Left,
    bool Unclear)
{
    /// <summary>Everything known was taken and nothing is unclear: the row goes.</summary>
    public bool UsedUp => !Unclear && Left.Count == 0;
}

public static partial class Pantry
{
    /// <summary>
    /// Which pantry rows a cooked recipe used and how much of them (ADR 0040 point 4). An entry
    /// (from <see cref="ShoppingList.FromRecipe"/>: substitutes applied, scaled to the party)
    /// uses a row with the same item key or one the row's name covers
    /// (<see cref="PantryCoverage.Covers"/>, "Basmatireis" for "Reis"). Amounts in the row's unit
    /// (or g/kg, ml/l) are taken out, never below zero; everything else marks the row as unclear.
    /// Staples (salt, pepper, oil, water) are left out. Rows come in pantry order.
    /// </summary>
    public static IReadOnlyList<PantryUse> Used(IReadOnlyList<PantryItem> pantry, IEnumerable<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(entries);

        var lines = entries
            .Where(e => !string.IsNullOrWhiteSpace(e.Name) && !PantryCoverage.Staples.Contains(e.Name.Trim(), StringComparer.OrdinalIgnoreCase))
            .ToList();
        var uses = new List<PantryUse>();
        var claimed = new HashSet<ShoppingEntry>(ReferenceEqualityComparer.Instance);
        foreach (var item in pantry)
        {
            var used = lines.Where(e => !claimed.Contains(e) && Uses(item, e)).ToList();
            if (used.Count == 0)
            {
                continue;
            }

            claimed.UnionWith(used);
            uses.Add(TakeOut(item, used));
        }

        return uses;
    }

    /// <summary>
    /// Saves the cooked sheet: rows used up (automatically or ticked as "empty" in
    /// <paramref name="emptyKeys"/>) go, the others keep what is left and count as opened from
    /// <paramref name="today"/> on (the pack is open now), unless they were opened earlier.
    /// </summary>
    public static IReadOnlyList<PantryItem> TakeOut(
        IReadOnlyList<PantryItem> pantry, IReadOnlyList<PantryUse> uses, IReadOnlyCollection<string> emptyKeys, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(uses);
        ArgumentNullException.ThrowIfNull(emptyKeys);

        var byKey = uses.ToDictionary(u => u.Key);
        return [.. pantry
            .Where(p => !(byKey.TryGetValue(p.Key, out var use) && (use.UsedUp || emptyKeys.Contains(p.Key))))
            .Select(p => byKey.TryGetValue(p.Key, out var use) && use.Taken.Count > 0
                ? p with { Amounts = use.Left, Opened = p.Opened ?? today }
                : p)];
    }

    private static bool Uses(PantryItem item, ShoppingEntry entry) =>
        ShoppingList.KeyOf(entry.Name) == item.Key || PantryCoverage.Covers(item.Name, entry.Name.Trim());

    private static PantryUse TakeOut(PantryItem item, IReadOnlyList<ShoppingEntry> used)
    {
        var left = item.Amounts.ToList();
        var taken = new List<PantryAmount>();
        var unclear = left.Count == 0;
        foreach (var entry in used)
        {
            var at = entry.Amount is > 0 ? left.FindIndex(a => Factor(entry.Unit, a.Unit) is not null) : -1;
            if (at < 0)
            {
                unclear = true;
                continue;
            }

            var have = left[at];
            var take = Math.Min(have.Amount, entry.Amount!.Value * Factor(entry.Unit, have.Unit)!.Value);
            taken = [.. Sum(taken, [have with { Amount = take }])];
            var rest = Math.Round(have.Amount - take, 3);
            if (rest > 0)
            {
                left[at] = have with { Amount = rest };
            }
            else
            {
                left.RemoveAt(at);
            }
        }

        return new PantryUse(item.Key, item.Name, taken, left, unclear);
    }

    /// <summary>
    /// Factor from the recipe unit into the pantry unit: 1 for the same unit (or both none),
    /// 1000 for kg into g or l into ml and back; null when they do not convert.
    /// </summary>
    internal static double? Factor(string? from, string? to)
    {
        var a = Unit(from);
        var b = Unit(to);
        return a == b ? 1 : Convert(a, b);
    }

    private static double? Convert(string from, string to) =>
        Base.TryGetValue(from, out var x) && Base.TryGetValue(to, out var y) && x.Dimension == y.Dimension
            ? x.Size / y.Size
            : null;

    private static string Unit(string? unit) => (unit ?? "").Trim().TrimEnd('.').ToUpperInvariant();

    private static readonly Dictionary<string, (char Dimension, double Size)> Base = new()
    {
        ["G"] = ('m', 1),
        ["KG"] = ('m', 1000),
        ["ML"] = ('v', 1),
        ["CL"] = ('v', 10),
        ["DL"] = ('v', 100),
        ["L"] = ('v', 1000),
    };
}
