using System.Globalization;

namespace DAOlicious.Data;

/// <summary>An amount of a pantry item in one unit ("500 g", "2 Stück", or just "2").</summary>
/// <param name="Amount">How much, greater than zero.</param>
/// <param name="Unit">Unit as the recipe or the person wrote it; null = a count without unit.</param>
public sealed record PantryAmount(double Amount, string? Unit);

/// <summary>
/// One item at home, the shopping list's third state (ADR 0040): to buy, in the cart, at home.
/// One row per item key, shared with the list, prices and products.
/// </summary>
/// <param name="Key">Merge key of the name (<see cref="ShoppingList.KeyOf"/>).</param>
/// <param name="Name">Display name (a substitute goes in under its own name).</param>
/// <param name="Amounts">Known amounts, one per unit; empty = amount unknown.</param>
/// <param name="Department">Store department (ADR 0024), for grouping like the list.</param>
/// <param name="Added">When it last came home.</param>
/// <param name="Opened">When it was opened; null = closed or not said.</param>
/// <param name="Source">How it came in: <see cref="Pantry.FromTrip"/>, <see cref="Pantry.ByHand"/> or <see cref="Freezer.Cooked"/>.</param>
public sealed record PantryItem(
    string Key,
    string Name,
    IReadOnlyList<PantryAmount> Amounts,
    string Department,
    DateOnly Added,
    DateOnly? Opened = null,
    string Source = Pantry.ByHand);

/// <summary>
/// Pure pantry rules (wish 20b): putting the ticked-off lines away, adding by hand, changing
/// amount and opened date, using up. No I/O; dates come in as input (deterministic).
/// </summary>
public static class Pantry
{
    /// <summary>Source of a row put away from the list ("Einräumen").</summary>
    public const string FromTrip = "trip";

    /// <summary>Source of a row added by hand.</summary>
    public const string ByHand = "hand";

    /// <summary>
    /// Puts ticked-off list entries away: entries of the same item become one row with their
    /// amounts summed per unit. An item already at home gets the new amounts added (same unit)
    /// and today's date; its opened date stays, because the open pack is still there.
    /// </summary>
    public static IReadOnlyList<PantryItem> PutAway(IReadOnlyList<PantryItem> pantry, IEnumerable<ShoppingEntry> entries, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(entries);

        var result = pantry.ToList();
        foreach (var group in entries.Where(e => !string.IsNullOrWhiteSpace(e.Name)).GroupBy(e => ShoppingList.KeyOf(e.Name)))
        {
            var amounts = group.Where(e => e.Amount is > 0).Select(e => new PantryAmount(e.Amount!.Value, CleanUnit(e.Unit)));
            var department = ShoppingDepartments.Normalize(group.Select(e => e.Department).FirstOrDefault(d => d is not null));
            var at = result.FindIndex(p => p.Key == group.Key);
            result = at < 0
                ? [.. result, new PantryItem(group.Key, group.First().Name.Trim(), Sum([], amounts), department, today, Source: FromTrip)]
                : [.. result.Select((p, i) => i == at ? p with { Amounts = Sum(p.Amounts, amounts), Added = today } : p)];
        }

        return result;
    }

    /// <summary>Adds an item by hand; an item already at home stays as it is.</summary>
    public static IReadOnlyList<PantryItem> Add(IReadOnlyList<PantryItem> pantry, string name, string department, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        var clean = string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        var key = ShoppingList.KeyOf(clean);
        return key.Length == 0 || pantry.Any(p => p.Key == key)
            ? pantry
            : [.. pantry, new PantryItem(key, clean, [], ShoppingDepartments.Normalize(department), today)];
    }

    /// <summary>
    /// Sets what is left of an item (one amount, or none = unknown) and its opened date.
    /// An unknown key leaves the pantry unchanged.
    /// </summary>
    public static IReadOnlyList<PantryItem> Update(IReadOnlyList<PantryItem> pantry, string key, PantryAmount? left, DateOnly? opened)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        IReadOnlyList<PantryAmount> amounts = left is { Amount: > 0 } a ? [a with { Unit = CleanUnit(a.Unit) }] : [];
        return [.. pantry.Select(p => p.Key == key ? p with { Amounts = amounts, Opened = opened } : p)];
    }

    /// <summary>Removes a used-up item.</summary>
    public static IReadOnlyList<PantryItem> UseUp(IReadOnlyList<PantryItem> pantry, string key)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        return [.. pantry.Where(p => p.Key != key)];
    }

    /// <summary>Items grouped by department in the default walking order, names sorted within.</summary>
    public static IReadOnlyList<(string Department, IReadOnlyList<PantryItem> Items)> ByDepartment(IEnumerable<PantryItem> pantry)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        var compare = StringComparer.Create(CultureInfo.GetCultureInfo("de-CH"), ignoreCase: true);
        return [.. pantry
            .GroupBy(p => ShoppingDepartments.Normalize(p.Department))
            .OrderBy(g => ShoppingDepartments.Rank(g.Key))
            .Select(g => (g.Key, (IReadOnlyList<PantryItem>)[.. g.OrderBy(p => p.Name, compare)]))];
    }

    /// <summary>Amounts for display ("500 g + 2 Stück"), empty when none are known.</summary>
    public static string Format(IReadOnlyList<PantryAmount> amounts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(amounts);
        return string.Join(" + ", amounts.Select(a =>
        {
            var number = a.Amount.ToString("0.##", culture);
            return a.Unit is null ? number : $"{number} {a.Unit}";
        }));
    }

    private static IReadOnlyList<PantryAmount> Sum(IEnumerable<PantryAmount> existing, IEnumerable<PantryAmount> added) =>
        [.. existing.Concat(added)
            .GroupBy(a => a.Unit ?? "", StringComparer.OrdinalIgnoreCase)
            .Select(g => new PantryAmount(g.Sum(a => a.Amount), g.First().Unit))];

    private static string? CleanUnit(string? unit) => string.IsNullOrWhiteSpace(unit) ? null : unit.Trim();
}
