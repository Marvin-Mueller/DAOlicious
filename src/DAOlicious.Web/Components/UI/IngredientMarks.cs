using DAOlicious.Data;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Links problematic flags to the recipe's ingredient lines, so the ingredient list can
/// mark them at a glance. Flags store the canonical name of their line; older rows only the
/// knowledge base's display name ("Sahne (Rahm)"), compared without the bracketed part.
/// Always case-insensitive. Pure string matching on stored data; no knowledge-base lookup.
/// All or nothing: if any flag finds no line (e.g. "Eier (Huhn)" vs "ei"), no line is marked,
/// because unmarked problem lines would look safe. The verdict panel always lists every flag.
/// </summary>
public static class IngredientMarks
{
    /// <summary>For each ingredient line (same order), the flag it belongs to, or null; all null when not every flag matched.</summary>
    public static IReadOnlyList<FlaggedIngredientDto?> Match(
        IReadOnlyList<RecipeIngredientDto> ingredients,
        IReadOnlyList<FlaggedIngredientDto> flags)
    {
        ArgumentNullException.ThrowIfNull(ingredients);
        ArgumentNullException.ThrowIfNull(flags);

        var byName = new Dictionary<string, FlaggedIngredientDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var flag in flags)
        {
            _ = byName.TryAdd(Normalize(flag.CanonicalName ?? flag.DisplayName), flag);
        }

        var marks = ingredients.Select(i => byName.GetValueOrDefault(Normalize(i.CanonicalName))).ToList();
        var matched = marks.OfType<FlaggedIngredientDto>().Distinct().Count();
        return matched == byName.Count ? marks : [.. marks.Select(_ => (FlaggedIngredientDto?)null)];
    }

    /// <summary>"Sahne (Rahm)" → "sahne".</summary>
    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var bracket = name.IndexOf('(', StringComparison.Ordinal);
        var core = bracket >= 0 ? name[..bracket] : name;
        return core.Trim().ToUpperInvariant();
    }
}
