using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// What stands around a meat word and decides whether it names real meat: what it is made of
/// ("Würstchen aus Soja"), whom it is from ("Tofu Hackfleisch vom Weiderind") and how far the name
/// of a meat-free brand reaches ("Quorn Hack Speck").
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// "Würstchen aus Soja", "Frikadellen (aus Tofu)": a meat word made of a plant protein is that
    /// protein. The meat stays when anything else than another plant food is named with it ("aus Soja und Weiderind").
    /// </summary>
    private List<(TraitEntry Entry, int End)> WithoutMeatMadeOfPlants(
        List<(TraitEntry Entry, int End)> found, string text, List<int> gaps, int nameLength)
    {
        var made = found.FindAll(f => (f.Entry.MeatForm || f.Entry.Cut) && (f.Entry.Contains & AnyMeat) != FoodTraits.None
            && IsMadeOfPlants(f, found, text, gaps));
        if (made.Count == 0)
        {
            return found;
        }

        // The name leaves out what the bracket says ("Würstchen" for "Würstchen (aus Soja)"): the line speaks for it.
        bool IsNameOfMade((TraitEntry Entry, int End) f)
        {
            return f.End <= nameLength && ProductFormRegex().IsMatch(text[f.End..nameLength])
                && made.Exists(m => m.Entry == f.Entry)
                && found.TrueForAll(o => o.Entry != f.Entry || o.End <= nameLength || made.Contains(o));
        }

        return found.ConvertAll(f => made.Contains(f) || IsNameOfMade(f)
            ? WithoutMeat(f, f.Entry.MeatForm && !f.Entry.ByTitle ? MeatBinders : FoodTraits.None)
            : f);
    }

    private static bool IsMadeOfPlants(
        (TraitEntry Entry, int End) meat, List<(TraitEntry Entry, int End)> found, string text, List<int> gaps)
    {
        // "Rinderhack aus Soja" names its animal and stays meat.
        var start = meat.End - meat.Entry.Key.Length;
        if (OriginBehind(meat.End, text) is not ("aus", var at)
            || found.Exists(f => f.End == start && (f.Entry.Contains & AnyMeat) != FoodTraits.None))
        {
            return false;
        }

        // "Aus 50 % Soja": the other half may be meat.
        if (gaps.Contains(at - 1))
        {
            return false;
        }

        at += MaterialAdjectiveRegex().Match(text[at..]).Length;
        var isProtein = false;
        while (FoodAt(at, found) is { } food && (food.Entry.Contains & AnyMeat) == FoodTraits.None)
        {
            isProtein |= food.Entry.Protein;
            var end = food.End + MaterialTailRegex().Match(text[food.End..]).Length;
            var rest = text[end..];
            if (rest.Length == 0 || gaps.Contains(end) || NextPartRegex().IsMatch(rest))
            {
                return isProtein && !CasingRegex().IsMatch(rest);
            }

            if (AndRegex().Match(rest) is not { Success: true } and)
            {
                return false;
            }

            at = end + and.Length;
        }

        return false;
    }

    /// <summary>
    /// "Tofu Hackfleisch vom Weiderind", "… von der Kuh": what a meat word is from, when nothing says
    /// it is no animal. Known are plant foods, packs, places and makers; everything else keeps the meat.
    /// </summary>
    private static bool IsOfUnknownOrigin((TraitEntry Entry, int End) meat, List<(TraitEntry Entry, int End)> found, string text)
    {
        if (OriginBehind(meat.End, text) is not (_, var at))
        {
            return false;
        }

        at += MaterialAdjectiveRegex().Match(text[at..]).Length;
        return !NoAnimalRegex().IsMatch(text[at..])
            && !(FoodAt(at, found) is { } food && ((food.Entry.Contains | food.Entry.MayContain) & AnyMeat) == FoodTraits.None);
    }

    /// <summary>
    /// The word that starts an origin right behind the name of a food, and where the origin begins.
    /// A comma or bracket in between changes nothing: "Tofu-Hack, vom Weiderind".
    /// </summary>
    private static (string Word, int Start)? OriginBehind(int end, string text) =>
        LinkWordRegex().Match(text, end) is { Success: true, Value: "vom" or "von" or "aus" } link
            && ProductFormRegex().IsMatch(text[end..link.Index].TrimEnd())
            && link.Index + link.Length < text.Length
            ? (link.Value, link.Index + link.Length + 1)
            : null;

    private static (TraitEntry Entry, int End)? FoodAt(int start, List<(TraitEntry Entry, int End)> found) =>
        found.FindIndex(f => f.End - f.Entry.Key.Length == start) is >= 0 and var index ? found[index] : null;

    /// <summary>What mince or strips of a brand are sold as ("Quorn Hack Frikadellen"), other than sausage.</summary>
    private static readonly string[] Dishes = ["frikadelle", "bulette", "hackbaell", "gyros", "doener", "cevapcici"];

    /// <summary>
    /// What a brand hands on: "Quorn Chicken Schnitzel", "Quorn Hack Chicken" are one product, but bacon,
    /// broth or a sausage behind another meat word is a food of its own ("Quorn Hack Speck").
    /// </summary>
    private static bool MayFollowInBrandName(TraitEntry front, TraitEntry meat, string gap) =>
        (!gap.Contains(' ', StringComparison.Ordinal) && !front.Species)
        || meat.Species || meat.Cut || (meat.MeatForm && (front.Species || meat.ByTitle || Dishes.Contains(meat.Key, StringComparer.Ordinal)));

    private static bool HasMeatWordBetween(List<(TraitEntry Entry, int End)> found, int from, int to) =>
        found.Exists(f => f.End - f.Entry.Key.Length >= from && f.End <= to && (f.Entry.Contains & AnyMeat) != FoodTraits.None);

    /// <summary>
    /// "planted.chicken" is one name. Behind any other word a dot is a missing space, and
    /// "Tofu.Hackfleisch" are two foods.
    /// </summary>
    private string WithoutDotsInBrands(string written) =>
        DotBetweenLettersRegex().Replace(written, dot =>
            Entries.Any(e => e.MeatFree && Fold(written[..dot.Index]).EndsWith(e.Key, StringComparison.Ordinal)) ? " " : dot.Value);

    [GeneratedRegex(@"(?<=\p{L})\.(?=\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex DotBetweenLettersRegex();

    /// <summary>What is cooked or rendered out of an animal: no meat-free brand makes it.</summary>
    [GeneratedRegex(@"\A[a-z]{0,2} ?(?:kraft)?(?:bruehe|fond|bouillon|jus|schmalz|fett|talg)", RegexOptions.CultureInvariant)]
    private static partial Regex StockRegex();

    [GeneratedRegex(@"\A(?:(?:bio|texturiert|geraeuchert|fermentiert|mariniert|fest|rein)(?:e[mnrs]?)? )+", RegexOptions.CultureInvariant)]
    private static partial Regex MaterialAdjectiveRegex();

    [GeneratedRegex(@"\A(?:n|s|e|en)?(?: ?(?:protein|eiweiss|isolat|konzentrat|granulat|schnetzel|bohnen?|gluten))*(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex MaterialTailRegex();

    [GeneratedRegex(@"\A (?:und|oder|sowie) ", RegexOptions.CultureInvariant)]
    private static partial Regex AndRegex();

    /// <summary>Words behind the material that start something else, with its own food if it has one.</summary>
    [GeneratedRegex(@"\A (?:mit|in|im|fuer|zum|zur|nach|ohne|gewuerzt|mariniert|(?:an)?gebraten|vegan)(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex NextPartRegex();

    /// <summary>"Würstchen aus Soja im Naturdarm": the casing is from an animal.</summary>
    [GeneratedRegex(@"darm|saitling", RegexOptions.CultureInvariant)]
    private static partial Regex CasingRegex();

    [GeneratedRegex(
        @"\A(?:(?:der|dem|den|einer|einem|eigener|unserem) )?(?:grill|rost|blech|block|stueck|spiess|ofen|pfanne|wok|hand|vortag|gestern|glas|dose|packung|beutel|kuehlregal|kuehltheke|tiefkuehler|supermarkt|bioladen|biomarkt|reformhaus|asialaden|markt|herstellung|pflanzen|pflanzlich"
        + @"|taifun|ruegenwalder|alnatura|dmbio|like meat|garden gourmet|beyond|veganz|migros|coop|rewe|edeka|aldi|lidl|denns)",
        RegexOptions.CultureInvariant)]
    private static partial Regex NoAnimalRegex();
}
