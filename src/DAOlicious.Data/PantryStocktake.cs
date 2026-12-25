namespace DAOlicious.Data;

/// <summary>A food seen on a walk along the shelves.</summary>
/// <param name="Name">Its shopping name.</param>
/// <param name="Quantity">Package size or number of pieces as text, empty when unknown.</param>
/// <param name="Department">Store department.</param>
public sealed record SeenFood(string Name, string? Quantity, string Department);

/// <summary>Taking stock: what a walk along fridge and cupboards adds (ADR 0098).</summary>
public static partial class Pantry
{
    /// <summary>
    /// Adds what is not at home yet. An item already there stays exactly as it is: seeing it again
    /// is no new purchase, and the size on its package says nothing about what is left in it.
    /// </summary>
    public static IReadOnlyList<PantryItem> TakeStock(IReadOnlyList<PantryItem> pantry, IEnumerable<SeenFood> seen, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(seen);
        var result = pantry.ToList();
        var known = result.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var food in seen)
        {
            var name = ShoppingList.CleanName(Clean(food.Name));
            var key = ShoppingList.KeyOf(name);
            if (key.Length > 0 && known.Add(key))
            {
                IReadOnlyList<PantryAmount> amounts = ParseQuantity(food.Quantity) is { } amount ? [amount] : [];
                result.Add(new PantryItem(key, name, amounts, ShoppingDepartments.Normalize(food.Department), today, Source: FromScan));
            }
        }

        return result;
    }
}
