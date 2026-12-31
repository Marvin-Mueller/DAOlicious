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
    private static readonly string[] OtherFruits =
    [
        "heidelbeer", "blaubeer", "johannisbeer", "cassis", "stachelbeer", "preiselbeer", "cranberry", "holunder", "holunderbeer",
        "holunderblueten", "sanddorn", "feige", "ananas", "mango", "maracuja", "passionsfrucht", "papaya", "litschi", "guave", "kiwi",
        "banane", "kokos", "dattel", "granatapfel", "melone", "wassermelone", "traube", "rhabarber", "orange", "blutorange", "bitterorange",
        "mandarine", "clementine", "klementine", "zitrone", "limette", "limone", "grapefruit", "yuzu", "kumquat", "zwiebel", "chili",
        "kuerbis", "ingwer", "karotte", "ruebli"
    ];

    /// <summary>What ice may be named after: other fruit and the flavours that <see cref="FlavouredIces"/> reads as fruit ice.</summary>
    private static readonly string[] IceFlavours =
    [
        .. OtherFruits,
        "kaffee", "espresso", "cappuccino", "mokka", "tiramisu", "karamel", "karamell", "caramel", "toffee", "nougat", "cookie",
        "pfefferminz", "minz", "zimt", "malaga", "rosine", "honig", "matcha", "lebkuchen", "marzipan", "krokant", "eierlikoer", "mohn",
        "lavendel", "vanille", "schoko", "schokolade", "salz"
    ];

    private static readonly string[] StrudelFillings =
    [
        .. OtherFruits,
        "topfen", "quark", "rahm", "milchrahm", "mohn", "nuss", "haselnuss", "walnuss", "mandel", "kartoffel", "erdaepfel", "kraut",
        "weisskraut", "sauerkraut", "spinat", "lauch", "pilz", "champignon", "kaese", "feta", "lachs", "fisch", "fleisch", "hackfleisch",
        "schinken", "speck", "blutwurst"
    ];

    /// <summary>Whole words in front of a fruit that name no food: amounts, packs, and how it is made or looks.</summary>
    private const string NoFood =
        "[0-9]+[a-z]*|(?:k|m)?g|[mcd]?l|el|tl|ca|etwa|circa|gramm|(?:ess|tee)loeffel|glas|glaeser|becher|dosen?|buechsen?|portion(?:en)?|stueck|kugeln?|etwas|wenig|eine?[mnrs]?"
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
        return foods.Count > 0 && foods.TrueForAll(word => IsMadeOf(word, listed));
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

    /// <summary>
    /// true = the word is a chain of nothing but these foods ("wildheidelbeeren", "mangomaracuja"). A loop and not a
    /// regex: imported pages are foreign text, so it must not backtrack, and the regex engine that cannot costs the scorer
    /// 10 MB at every start, on a server that has little to spare (ADR 0009).
    /// </summary>
    private static bool IsMadeOf(string word, string[] foods)
    {
        var chainEnds = new bool[word.Length + 1];
        chainEnds[0] = true;
        for (var start = 0; start < word.Length; start++)
        {
            if (!chainEnds[start])
            {
                continue;
            }

            foreach (var origin in FruitOrigins)
            {
                if (!StartsAt(word, start, origin))
                {
                    continue;
                }

                var foodStart = start + origin.Length;
                foreach (var food in foods)
                {
                    if (!StartsAt(word, foodStart, food))
                    {
                        continue;
                    }

                    var foodEnd = foodStart + food.Length;
                    foreach (var ending in FruitEndings)
                    {
                        chainEnds[foodEnd + (StartsAt(word, foodEnd, ending) ? ending.Length : 0)] = true;
                    }
                }
            }
        }

        return word.Length > 0 && chainEnds[^1];
    }

    private static bool StartsAt(string word, int start, string part) => word.AsSpan(start).StartsWith(part, StringComparison.Ordinal);

    private static readonly string[] FruitOrigins = ["", "wald", "wild", "garten"];
    private static readonly string[] FruitEndings = ["", "n", "en", "s"];

    [GeneratedRegex($"^(?:{NoFood})$", RegexOptions.CultureInvariant)]
    private static partial Regex NoFoodInFrontRegex();
}
