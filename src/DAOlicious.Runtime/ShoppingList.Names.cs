using System.Globalization;

namespace DAOlicious.Data;

/// <summary>Names on the shopping list: cleaning, comparing, and what a recipe line is called.</summary>
public static partial class ShoppingList
{
    /// <summary>Maximum length of an own entry's name.</summary>
    public const int MaxNameLength = 80;

    /// <summary>An own entry's name as it is stored: trimmed and at most <see cref="MaxNameLength"/> long.</summary>
    public static string CleanName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var clean = name.Trim();
        return clean.Length > MaxNameLength ? clean[..MaxNameLength] : clean;
    }

    /// <summary>Merge key of a name: trimmed, single spaces, upper case.</summary>
    public static string KeyOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToUpperInvariant();
    }

    /// <summary>
    /// Flag and line match by canonical name. Old rows without it fall back to the display name
    /// without its SIGHI suffix ("Sahne (Rahm)" → "sahne"); what still does not match is caught
    /// by the safety net in <see cref="FromRecipe"/>.
    /// </summary>
    private static bool BelongsTo(FlaggedIngredientDto flag, RecipeIngredientDto line)
    {
        if (string.IsNullOrWhiteSpace(line.CanonicalName))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(flag.CanonicalName))
        {
            return string.Equals(flag.CanonicalName, line.CanonicalName, StringComparison.OrdinalIgnoreCase);
        }

        var display = flag.DisplayName ?? "";
        var paren = display.IndexOf('(', StringComparison.Ordinal);
        var stem = (paren > 0 ? display[..paren] : display).Trim();
        return string.Equals(display.Trim(), line.CanonicalName.Trim(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(stem, line.CanonicalName.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// What a line is, without amount, in the recipe's own wording (also used for "not counted"
    /// in the nutrition note); the SIGHI name only appears in "instead of …".
    /// </summary>
    public static string NameOf(RecipeIngredientDto line)
    {
        ArgumentNullException.ThrowIfNull(line);
        // The recipe's own wording ("Zucchini") is more precise than a generic canonical name.
        var name = string.IsNullOrWhiteSpace(line.Item) ? WithoutQuantity(line.RawText, line.Unit, line.Amount is not null) : line.Item.Trim();
        if (name.Length == 0)
        {
            name = line.CanonicalName.Trim();
        }

        return name.Length == 0 ? name : char.ToUpper(name[0], CultureInfo.GetCultureInfo("de-CH")) + name[1..];
    }

    /// <summary>Words the ingest skips in front of an amount ("etwa 200 g Mehl"): without it they say nothing.</summary>
    private static readonly HashSet<string> RoughWords = new(
        ["etwa", "ca", "circa", "ungefähr", "ungefaehr", "rund", "gut", "knapp", "maximal", "max", "mindestens", "mind", "jeweils"],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>"800 g Kartoffeln" → "Kartoffeln", "1 Prise Muskat" → "Muskat", "1 kg Kartoffeln" stored as 1000 g → "Kartoffeln" (amount and unit stay separate fields).</summary>
    private static string WithoutQuantity(string raw, string? unit, bool hasAmount)
    {
        var tokens = (raw ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // "je 1 gelbe und rote Peperoni": the stored amount already counts both.
        var first = Array.FindIndex(tokens, IngredientAmount.HasNumber);
        var start = hasAmount && first > 0
            && (IngredientAmount.IsEach(tokens, first) || tokens[..first].All(t => RoughWords.Contains(t.TrimEnd('.'))))
            ? first
            : 0;
        while (start < tokens.Length && IngredientAmount.HasNumber(tokens[start]))
        {
            start++;
        }

        // The stored unit may be normalised ("1 kg" is stored as 1000 g), so any known unit word
        // right after the amount goes, not only the stored one. Without a stored amount the
        // word stays ("Prise Muskat"): it is then the only quantity the list shows.
        if (start > 0 && start < tokens.Length
            && ((hasAmount && WrittenUnits.IsUnit(tokens[start].TrimEnd('.'), unit))
                || (!string.IsNullOrWhiteSpace(unit)
                    && string.Equals(tokens[start].TrimEnd('.'), unit.Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase))))
        {
            start++;
        }

        return string.Join(' ', tokens.Skip(start));
    }
}
