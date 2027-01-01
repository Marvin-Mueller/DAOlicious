namespace DAOlicious.Data;

/// <summary>
/// Drawn icons for the lines of the shopping list (docs/features/ingredient-icons.md): the icon the
/// ingest stamped on a recipe line or substitute of the same name. Only stored names are compared,
/// and only whole ones: "Milchreis" is no milk, and a wrong picture is worse than none.
/// </summary>
public static class ShoppingIcons
{
    private const string Organic = "Bio";

    /// <summary>The lines, each with the icon of its name; null where no stored name has one.</summary>
    /// <param name="lines">Lines of the list.</param>
    /// <param name="known">Icon per stored name, case ignored (<see cref="IRecipeQuery.IngredientIcons"/>).</param>
    public static IReadOnlyList<ShoppingLine> Mark(IEnumerable<ShoppingLine> lines, IReadOnlyDictionary<string, string> known)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return [.. lines.Select(line => line with { Icon = For(line.Name, known) })];
    }

    /// <summary>The icon of a name as typed: "Tomaten", "Bio-Tomaten" and "tomate" are the same food.</summary>
    public static string? For(string? name, IReadOnlyDictionary<string, string> known)
    {
        ArgumentNullException.ThrowIfNull(known);
        var food = (name ?? "").Trim();
        if (food.Length > Organic.Length + 1
            && food.StartsWith(Organic, StringComparison.OrdinalIgnoreCase)
            && food[Organic.Length] is ' ' or '-')
        {
            food = food[(Organic.Length + 1)..].Trim();
        }

        // The plural in "-n" is the only ending that never makes another food ("Kohle" is no "Kohl").
        return food.Length == 0 ? null
            : known.GetValueOrDefault(food)
              ?? known.GetValueOrDefault(food + "n")
              ?? (food.EndsWith('n', StringComparison.OrdinalIgnoreCase) ? known.GetValueOrDefault(food[..^1]) : null);
    }

    /// <summary>
    /// Icon per name from what the ingest stored. A name that got different icons, or none on some
    /// lines, is ambiguous and left out.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Agreed(IEnumerable<(string Name, string? Icon)> stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return stored
            .Where(s => !string.IsNullOrWhiteSpace(s.Name))
            .GroupBy(s => s.Name.Trim(), s => s.Icon, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Name: g.Key, Icons: g.Distinct(StringComparer.Ordinal).Take(2).ToList()))
            .Where(g => g.Icons is [not null])
            .ToDictionary(g => g.Name, g => g.Icons[0]!, StringComparer.OrdinalIgnoreCase);
    }
}
