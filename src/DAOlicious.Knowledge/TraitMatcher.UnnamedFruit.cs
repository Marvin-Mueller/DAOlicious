using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Foods made of fruit nobody named. "Konfitüre" may be peach, "Heidelbeerkonfitüre" is not; "Obstsalat ohne
/// Erdbeeren" may still hold peach, because one kind left out says nothing about the rest of the group.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>Folded foods outside the LTP group that jam, compote, fruit ice or strudel is made of.</summary>
    private const string OtherFruit =
        "heidelbeer|blaubeer|johannisbeer|cassis|stachelbeer|preiselbeer|cranberry|holunder(?:beer|blueten)?|sanddorn|feige|ananas|mango|maracuja"
        + "|passionsfrucht|papaya|litschi|guave|kiwi|banane|kokos|dattel|granatapfel|(?:wasser)?melone|traube|rhabarber|(?:blut|bitter)?orange|mandarine|clementine"
        + "|klementine|zitrone|limette|limone|grapefruit|yuzu|kumquat|zwiebel|chili|kuerbis|ingwer|karotte|ruebli";

    /// <summary>Flavours of ice that <see cref="FlavouredIces"/> reads as fruit ice.</summary>
    private const string Flavour =
        "kaffee|espresso|cappuccino|mokka|tiramisu|karamell?|caramel|toffee|nougat|cookie|pfefferminz|minz|zimt|malaga|rosine|honig|matcha|lebkuchen"
        + "|marzipan|krokant|eierlikoer|mohn|lavendel|vanille|schoko(?:lade)?|salz";

    private const string StrudelFilling =
        "topfen|quark|rahm|milchrahm|mohn|nuss|haselnuss|walnuss|mandel|kartoffel|erdaepfel|kraut|weisskraut|sauerkraut|spinat|lauch|pilz|champignon|kaese|feta|lachs|fisch"
        + "|fleisch|hackfleisch|schinken|speck|blutwurst";

    /// <summary>Whole words in front of a fruit that name no food: amounts, packs, and how it is made or looks.</summary>
    private const string NoFood =
        "[0-9]+[a-z]*|(?:k|m)?g|[mcd]?l|el|tl|ca|etwa|circa|gramm|(?:ess|tee)loeffel|glas|glaeser|becher|dosen?|portion(?:en)?|stueck|kugeln?|etwas|wenig|eine?[mnrs]?"
        + "|(?:bio|hausgemacht|selbstgemacht|selbst|gemacht|gekauft|fertig|gut|fein|warm|kalt|frisch|klein|gross|schwarz|rot)(?:e[mnrs]?)?";

    /// <summary>
    /// The matches, where an entry marked <see cref="TraitEntry.OneFruit"/> no longer may be fruit of the LTP group
    /// when every word in front of it in its name is made of listed other foods. Any other word there keeps the hint:
    /// "Vierfrucht-Orangen-Marmelade" may hold more than the orange.
    /// </summary>
    private static List<(TraitEntry Entry, int End)> WithNamedFruit(List<(TraitEntry Entry, int End)> found, string text, string written, List<int> segments)
    {
        if (!found.Exists(f => f.Entry.OneFruit))
        {
            return found;
        }

        List<int> nameStarts = [.. segments, .. LooseGaps(written).Select(g => g + 1)];
        return found.ConvertAll(f => f.Entry.OneFruit && NamesOtherFood(f, text, nameStarts)
            ? (f.Entry with { MayContain = f.Entry.MayContain & ~FoodTraits.LtpFoods }, f.End)
            : f);
    }

    private static bool NamesOtherFood((TraitEntry Entry, int End) match, string text, List<int> nameStarts)
    {
        var start = match.End - match.Entry.Key.Length;
        var nameStart = nameStarts.Where(s => s <= start).DefaultIfEmpty(0).Max();
        var listed = match.Entry.Key switch
        {
            "fruchteis" => IceFlavours,
            "strudel" => StrudelFillings,
            _ => OtherFruits,
        };
        var foods = text[nameStart..start].Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => !NoFoodInFrontRegex().IsMatch(word)).ToList();
        return foods.Count > 0 && foods.TrueForAll(listed.IsMatch);
    }

    /// <summary>"Müesli ohne Früchte" leaves every fruit out.</summary>
    private static bool LeavesOutAllFruit(string foldedWithout) =>
        Occurrences(foldedWithout, "fruechte", TraitMatchMode.Word).Any() || Occurrences(foldedWithout, "obst", TraitMatchMode.Word).Any();

    /// <summary>
    /// The LTP group when a fruit left out does not settle it. Only tomato does, and only in a food that
    /// is open because of tomato ("Pizzasauce ohne Tomaten", "Gemüse ohne Tomaten").
    /// </summary>
    private static FoodTraits StillOpen(List<TraitEntry> counted, List<TraitEntry> leftOut)
    {
        var tomatoIsOut = leftOut.Exists(e => e.Contains.HasFlag(FoodTraits.LtpFoods | FoodTraits.Nightshades));
        return counted.Exists(e => e.MayContain.HasFlag(FoodTraits.LtpFoods) && !(tomatoIsOut && e.MayContain.HasFlag(FoodTraits.Nightshades)))
            ? FoodTraits.LtpFoods
            : FoodTraits.None;
    }

    private static readonly Regex OtherFruits = MadeOf(OtherFruit);
    private static readonly Regex IceFlavours = MadeOf(OtherFruit + "|" + Flavour);
    private static readonly Regex StrudelFillings = MadeOf(OtherFruit + "|" + StrudelFilling);

    /// <summary>A word of nothing but these foods. Imported pages are foreign text, so it must not backtrack.</summary>
    private static Regex MadeOf(string foods) =>
        new($"^(?:(?:wald|wild|garten)?(?:{foods})(?:e?n|s)?)+$", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    [GeneratedRegex($"^(?:{NoFood})$", RegexOptions.CultureInvariant)]
    private static partial Regex NoFoodInFrontRegex();
}
