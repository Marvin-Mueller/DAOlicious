using System.Text.RegularExpressions;
using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Pasted words that are a shopping list, and its items. Told apart without a model: short lines without
/// sentences. A short recipe can look the same, so the check page offers to read it as one.
/// </summary>
public static partial class ListText
{
    /// <summary>At most this many lines are offered from one list.</summary>
    public const int MaxLines = 100;

    /// <summary>"500 g festkochende Kartoffeln (Bio)" fits, a step of a recipe rarely does.</summary>
    private const int MaxItemChars = 40;

    /// <summary>
    /// True when the text reads like a shopping list: at least two items, or one that a title or a
    /// checkbox marks as one.
    /// </summary>
    public static bool IsList(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var raw = RawLines(text);
        var least = raw.Count > 0 && (ListTitle().IsMatch(raw[0]) || raw.Exists(static l => Checkbox().IsMatch(l))) ? 1 : 2;
        return raw.Count >= 2 && raw.TrueForAll(static l => l.Length <= MaxItemChars && (l[^1] is not ('.' or '!' or '?') || Abbreviation().IsMatch(l)))
            && !raw.Exists(static l => RecipeHeading().IsMatch(l)) && Items(raw).Count >= least;
    }

    /// <summary>True when a list also says so itself, by its title or boxes to tick: then nobody has to be asked.</summary>
    public static bool SaysSo(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var raw = RawLines(text);
        return IsList(text) && (ListTitle().IsMatch(raw[0]) || raw.Exists(static l => Checkbox().IsMatch(l)));
    }

    /// <summary>
    /// The open items of a list: without bullets, a title and what is ticked already, each only once.
    /// </summary>
    public static IReadOnlyList<string> Items(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Items(RawLines(text));
    }

    /// <summary>The lines as shopping list names, each only once.</summary>
    public static IReadOnlyList<string> Names(IEnumerable<string> lines) =>
        [.. lines.Where(static l => !string.IsNullOrWhiteSpace(l)).Select(ShoppingList.CleanName).DistinctBy(ShoppingList.KeyOf, StringComparer.Ordinal).Take(MaxLines)];

    /// <summary>What an item is without its amount: "2 l Milch", "Milch 2 l" and "Milch" are the same thing to buy.</summary>
    public static string FoodKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return ShoppingList.KeyOf(IngredientAmount.Split(WithoutAmountBehind(name)).Name);
    }

    private static string WithoutAmountBehind(string name)
    {
        // Only with a unit: the number in "Mehl 550" or "Omega 3" belongs to the name.
        var words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 1; i < words.Length; i++)
        {
            var behind = string.Join(' ', words[i..]).Trim('(', ')');
            if (behind.Length > 0 && (char.IsLetter(behind[^1]) || behind[^1] == '.')
                && IngredientAmount.Split(behind, Abbreviation().Match(behind).Value, restMayBeEmpty: true) is { Amount: not null, Name: "" })
            {
                return string.Join(' ', words[..i]).TrimEnd(',', ':', '-', '–', ' ');
            }
        }

        return name;
    }

    private static IReadOnlyList<string> Items(List<string> raw) =>
        Names(raw.Where(static (l, i) => !Ticked().IsMatch(l) && !(i == 0 && ListTitle().IsMatch(l))).Select(static l => Bullet().Replace(l, "")));

    private static List<string> RawLines(string text) =>
        [.. text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    [GeneratedRegex(@"^(?:(?:[-*•–·]\s*)?\[\s*\]|[-*•–·☐◯○]|\d{1,2}[.)](?=\s))\s*")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"^(?:[-*•–·]\s*)?(?:\[[xX✓]\]|[☑☒✓✔✅])")]
    private static partial Regex Ticked();

    [GeneratedRegex(@"^(?:[-*•–·]\s*)?(?:\[[ xX✓]?\]|[☐☑☒✅])")]
    private static partial Regex Checkbox();

    // "Eier 6 Stk." ends no sentence.
    [GeneratedRegex(@"(?<!\p{L})(?:stk|stck|st|pckg?|pkg|pack|p\u00e4?ckch|fl|btl|bd|gl|ds|gr|kl|lt|mind|ca|evtl|usw|etc|pcs?|oz|lbs?|uds?|pz|aprox)\.$", RegexOptions.IgnoreCase)]
    private static partial Regex Abbreviation();

    // "Einkaufstaschen" and "Shopping bags" are things to buy: a word that is no list by itself is a title only alone or with a day.
    [GeneratedRegex(@"^(?:(?:einkaufs?(?:liste|zettel)|shopping list|lista de la compra)\b[^,]*|(?:einkauf|einkaufen|shopping|groceries|compras?)(?:\s+(?:(?:f\u00fcr|am|vom|for|on|para|del?)\s[^,]*|heute|morgen|today|tomorrow|hoy|\w+(?:tag|day|woch)|\d[\d./-]*))?\s*:?)$", RegexOptions.IgnoreCase)]
    private static partial Regex ListTitle();

    [GeneratedRegex(@"^(?:zutaten|zubereitung|anleitung|ingredients|method|directions|instructions|preparation|ingredientes|preparaci[oó]n|elaboraci[oó]n)\b", RegexOptions.IgnoreCase)]
    private static partial Regex RecipeHeading();
}
