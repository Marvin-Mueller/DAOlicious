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
        "heidelbeer|blaubeer|(?:schwarze |rote )?johannisbeer|cassis|stachelbeer|preiselbeer|cranberry|holunder(?:beer|blueten)?|sanddorn|feigen?|ananas|mango|maracuja"
        + "|passionsfrucht|papaya|litschi|guaven|kiwi|bananen?|kokos|dattel|granatapfel|(?:wasser)?melonen|trauben|rhabarber|(?:blut|bitter)?orangen|mandarinen|clementinen"
        + "|klementinen|zitronen|limetten|limonen|grapefruit|yuzu|kumquat|zwiebel|chili|kuerbis|ingwer|karotten|ruebli";

    /// <summary>Flavours of ice that <see cref="FlavouredIces"/> reads as fruit ice.</summary>
    private const string Flavour =
        "kaffee|espresso|cappuccino|mokka|tiramisu|karamell?|caramel|toffee|nougat|cookies?|pfefferminz|minz|zimt|malaga|rosinen|honig|matcha|lebkuchen"
        + "|marzipan|krokant|eierlikoer|mohn|lavendel";

    private const string StrudelFilling =
        "topfen|quark|rahm|milchrahm|mohn|nuss|haselnuss|walnuss|mandel|kartoffel|erdaepfel|kraut|weisskraut|sauerkraut|spinat|lauch|pilz|champignon|kaese|feta|lachs|fisch"
        + "|fleisch|hackfleisch|schinken|speck|blutwurst";

    /// <summary>
    /// The matches, where an entry marked <see cref="TraitEntry.OneFruit"/> no longer may be fruit of the LTP group
    /// when the word in front of it in its name is made of listed other foods. Any other word there keeps the hint.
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
        var front = match.Entry.Key switch
        {
            "fruchteis" => IceFlavourRegex(),
            "strudel" => StrudelFillingRegex(),
            _ => OtherFruitRegex(),
        };
        return front.IsMatch(text[nameStart..start]);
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

    private const string FrontStart = "(?:^| )(?:(?:(?:wald|wild|garten)?(?:" + OtherFruit;
    private const string FrontEnd = "))(?:e?n|s)? ?)+$";

    [GeneratedRegex(FrontStart + FrontEnd, RegexOptions.CultureInvariant)]
    private static partial Regex OtherFruitRegex();

    [GeneratedRegex(FrontStart + "|" + Flavour + FrontEnd, RegexOptions.CultureInvariant)]
    private static partial Regex IceFlavourRegex();

    [GeneratedRegex(FrontStart + "|" + StrudelFilling + FrontEnd, RegexOptions.CultureInvariant)]
    private static partial Regex StrudelFillingRegex();
}
