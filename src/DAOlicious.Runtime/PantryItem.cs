namespace DAOlicious.Data;

/// <summary>An amount of a pantry item in one unit ("500 g", "2 Stück", or just "2").</summary>
/// <param name="Amount">How much, greater than zero.</param>
/// <param name="Unit">Unit as the recipe or the person wrote it; null = a count without unit.</param>
public sealed record PantryAmount(double Amount, string? Unit);

/// <summary>
/// One item at home, the shopping list's third state (docs/features/pantry.md): to buy, in the cart, at home.
/// One row per item key, shared with the list, prices and products.
/// </summary>
/// <param name="Key">Merge key of the name (<see cref="ShoppingList.KeyOf"/>).</param>
/// <param name="Name">Display name (a substitute goes in under its own name).</param>
/// <param name="Amounts">Known amounts, one per unit; empty = amount unknown.</param>
/// <param name="Department">Store department (ADR 0024), for grouping like the list.</param>
/// <param name="Added">When it last came home.</param>
/// <param name="Opened">When it was opened; null = closed or not said.</param>
/// <param name="Source">How it came in: from a shopping trip, by hand (<see cref="ByHand"/>), from a scan or cooked for the freezer.</param>
public sealed record PantryItem(
    string Key,
    string Name,
    IReadOnlyList<PantryAmount> Amounts,
    string Department,
    DateOnly Added,
    DateOnly? Opened = null,
    string Source = PantryItem.ByHand)
{
    /// <summary>Source of a row added by hand.</summary>
    public const string ByHand = "hand";
}
