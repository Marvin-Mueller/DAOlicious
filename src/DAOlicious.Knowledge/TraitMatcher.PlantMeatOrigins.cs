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
            && IsMadeOfPlants(f, found, text, gaps, nameLength));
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
        (TraitEntry Entry, int End) meat, List<(TraitEntry Entry, int End)> found, string text, List<int> gaps, int nameLength)
    {
        // The canonical name and the line as written stand side by side, each speaks for itself.
        var (from, to) = meat.End <= nameLength ? (0, nameLength) : (nameLength, text.Length);
        var start = meat.End - meat.Entry.Key.Length;

        // "Aus 50 % Soja": the other half may be meat. "Rinderhack aus Soja", "Straußensteak aus Soja" name their animal.
        if (OriginBehind(meat.End, text) is not ("aus", var at) || at >= to || gaps.Contains(at - 1)
            || !SaysNothingOfMeat(from, start, found, text, gaps))
        {
            return false;
        }

        at += MaterialAdjectiveRegex().Match(text[at..to]).Length;
        var isProtein = false;
        while (FoodAt(at, found, text) is { } food && (food.Entry.Contains & AnyMeat) == FoodTraits.None)
        {
            isProtein |= food.Entry.Protein;
            var end = food.End + MaterialTailRegex().Match(text[food.End..]).Length;
            if (AndRegex().Match(text[end..to]) is { Success: true } and && !gaps.Contains(end))
            {
                at = end + and.Length;
                continue;
            }

            // Only a list of known animals could tell which unknown word is meat ("aus Soja, Weiderind"), so any of them keeps it.
            return isProtein && (end >= to || gaps.Contains(end) || NextPartRegex().IsMatch(text[end..to]))
                && SaysNothingOfMeat(end, to, found, text, gaps);
        }

        return false;
    }

    /// <summary>
    /// True when each word of a stretch of the line is a food without meat or a word that names no food:
    /// an amount, a preparation, how it is served. The word may begin in front of a meat word ("Grill|würstchen").
    /// </summary>
    private static bool SaysNothingOfMeat(int from, int to, List<(TraitEntry Entry, int End)> found, string text, List<int> gaps)
    {
        var start = from;
        while (start < to)
        {
            if (text[start] == ' ')
            {
                start++;
                continue;
            }

            var end = text.IndexOf(' ', start, to - start, StringComparison.Ordinal) is >= 0 and var space ? space : to;
            var foods = found.FindAll(f => f.End > start && f.End - f.Entry.Key.Length < end);
            if (foods.Exists(f => ((f.Entry.Contains | f.Entry.MayContain) & AnyMeat) != FoodTraits.None))
            {
                return false;
            }

            var word = text[start..end];
            if (WhatForRegex().IsMatch(word))
            {
                // "Zum Grillen", "für Kinder": what follows is no part of the food, up to the next thing named.
                var part = gaps.Where(g => g >= end && g < to).DefaultIfEmpty(to).Min();
                end = LinkWordRegex().Match(text[..part], end) is { Success: true } link ? link.Index : part;
            }
            else if (OriginWordRegex().IsMatch(word))
            {
                if (end + 1 >= to || EndOfOriginWithoutMeat(end + 1, found, text) is not { } known)
                {
                    return false;
                }

                end = known;
            }
            else if (!NoFoodWordRegex().IsMatch(word)
                && !foods.Exists(f => f.End >= end || FoodTailRegex().IsMatch(text[f.End..end])))
            {
                return false;
            }

            start = end;
        }

        return true;
    }

    /// <summary>
    /// "Tofu Hackfleisch vom Weiderind", "… von der Kuh": what a meat word is from, when nothing says
    /// it is no animal. Known are plant foods, packs, places and makers; everything else keeps the meat.
    /// </summary>
    private static bool IsOfUnknownOrigin((TraitEntry Entry, int End) meat, List<(TraitEntry Entry, int End)> found, string text)
    {
        // "Tofu-Hack aus dem Glas, vom Weiderind": one origin may follow another.
        for (var origin = OriginBehind(meat.End, text); origin is not null;)
        {
            if (EndOfOriginWithoutMeat(origin.Value.Start, found, text) is not { } end)
            {
                return true;
            }

            origin = NextOriginRegex().Match(text[end..]) is { Success: true } next ? (next.Value.Trim(), end + next.Length) : null;
        }

        return false;
    }

    /// <summary>Where an origin ends that is a plant food, a pack, a place or a maker; null for any other.</summary>
    private static int? EndOfOriginWithoutMeat(int at, List<(TraitEntry Entry, int End)> found, string text)
    {
        at += OriginArticleRegex().Match(text[at..]).Length;
        at += MaterialAdjectiveRegex().Match(text[at..]).Length;
        return FoodAt(at, found, text) switch
        {
            { } food when ((food.Entry.Contains | food.Entry.MayContain) & AnyMeat) == FoodTraits.None
                => food.End + MaterialTailRegex().Match(text[food.End..]).Length,
            null when NoAnimalRegex().Match(text[at..]) is { Success: true } known => at + known.Length,
            _ => null,
        };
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

    /// <summary>The food a word names: it starts the word ("<b>Soja</b>protein") or ends it ("Räucher<b>tofu</b>"). An animal in the word comes first.</summary>
    private static (TraitEntry Entry, int End)? FoodAt(int start, List<(TraitEntry Entry, int End)> found, string text)
    {
        var end = text.IndexOf(' ', start, StringComparison.Ordinal) is >= 0 and var space ? space : text.Length;
        var inWord = found.FindAll(f => f.End - f.Entry.Key.Length is var at && at >= start && at < end);
        var index = inWord.FindIndex(f => (f.Entry.Contains & AnyMeat) != FoodTraits.None);
        index = index >= 0 ? index : inWord.FindIndex(f => f.End - f.Entry.Key.Length == start);
        index = index >= 0 ? index : inWord.FindIndex(f => MaterialTailRegex().IsMatch(text[f.End..]));
        return index >= 0 ? inWord[index] : null;
    }

    /// <summary>What mince or strips of a brand are sold as ("Quorn Hack Frikadellen"), other than sausage.</summary>
    private static readonly string[] Dishes = ["frikadelle", "bulette", "hackbaell", "gyros", "doener", "cevapcici", "roulade"];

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
    /// "planted.chicken.schnitzel" is one name. Behind any other word a dot is a missing space, and
    /// "Tofu.Hackfleisch" are two foods.
    /// </summary>
    private string WithoutDotsInBrands(string written) =>
        DottedNameRegex().Replace(written, name =>
        {
            var dot = name.Value.IndexOf('.', StringComparison.Ordinal);
            while (dot >= 0 && !EndsWithBrand(written[..(name.Index + dot)]))
            {
                dot = name.Value.IndexOf('.', dot + 1, StringComparison.Ordinal);
            }

            return dot < 0 ? name.Value : name.Value[..dot] + name.Value[dot..].Replace('.', ' ');
        });

    private bool EndsWithBrand(string written) =>
        Fold(written) is var folded && Entries.Any(e => e.MeatFree && folded.EndsWith(e.Key, StringComparison.Ordinal));

    [GeneratedRegex(@"\p{L}+(?:\.\p{L}+)+", RegexOptions.CultureInvariant)]
    private static partial Regex DottedNameRegex();

    /// <summary>What is cooked or rendered out of an animal: no meat-free brand makes it.</summary>
    [GeneratedRegex(@"\A[a-z]{0,2} ?(?:kraft)?(?:bruehe?|fond|bouillon|jus|schmalz|fett|talg)(?:n|s|e|es)?(?: ?(?:pulver|wuerfel[ni]?|konzentrat|paste|extrakt))?(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex StockRegex();

    [GeneratedRegex(@"\A(?:(?:bio|texturiert|geraeuchert|fermentiert|mariniert|fest|rein)(?:e[mnrs]?)? )+", RegexOptions.CultureInvariant)]
    private static partial Regex MaterialAdjectiveRegex();

    [GeneratedRegex(@"\A(?:n|s|e|en)?(?: ?(?:protein|eiweiss|isolat|konzentrat|granulat|schnetzel|bohnen?|gluten))*(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex MaterialTailRegex();

    [GeneratedRegex(@"\A (?:und|oder|sowie) ", RegexOptions.CultureInvariant)]
    private static partial Regex AndRegex();

    /// <summary>Words behind the material that start something else.</summary>
    [GeneratedRegex(@"\A (?:mit|in|im|vom|von|aus|fuer|zum|zur|nach|ohne|gewuerzt|mariniert|(?:an)?gebraten|vegan)(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex NextPartRegex();

    /// <summary>Words that start what a food is for or like.</summary>
    [GeneratedRegex(@"\A(?:fuer|zum|zur|nach|ohne)\z", RegexOptions.CultureInvariant)]
    private static partial Regex WhatForRegex();

    /// <summary>What may follow a food in its word: endings and forms that add no other food.</summary>
    [GeneratedRegex(@"\A(?:n|s|e|en|er|es)?(?:protein|eiweiss|isolat|konzentrat|granulat|schnetzel|bohnen?|gluten|pulver|paste|sauce|sosse|dip|creme|oel|saft|stuecke?|scheiben?|wuerfel|streifen|ringe)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex FoodTailRegex();

    /// <summary>
    /// Whole words next to a meat word that name no animal: amounts, packs, sizes, kinds of sausage, preparations
    /// and plain sides. A word missing here only keeps the meat.
    /// </summary>
    [GeneratedRegex(
        @"\A(?:(?:k?g|mg|m?l|[cd]l|el|tl|ca|etwa|circa|evtl|je|a|x|stk|st|gr|pck|pkg|pkt)|(?:gramm|kilo|liter|essloeffel|teeloeffel|stueck|scheibe|packung|paeckchen|paket|beutel|dose|glas|becher|bund|handvoll|portion|person|streifen|wuerfel|ring|hand|kind)(?:chen|er|en|e|n|s)?"
        + @"|mit|in|im|und|oder|sowie|plus|etwas|wenig|viel|ein(?:e[mnrs]?)?|d(?:er|ie|as|em|en)|nicht|zu|sehr|gut|dazu|bereits|am"
        + @"|(?:grill|brat|rost|curry|knack|weiss|brueh|koch|mini|cocktail|party|wiener|frankfurter|nuernberger|thueringer|pulled|crispy|knusper)s?"
        + @"|(?:vegan|vegetarisch|pflanzlich|fleischlos|veggie|bio|gross|klein|fein|grob|dick|duenn|lang|kurz|frisch|warm|kalt|heiss|roh|fertig|fest|weich|zart|scharf|mild|wuerzig|knusprig|kross|goldbraun|saftig|lecker|hausgemacht|selbstgemacht|natur|klassisch|tk|tiefgekuehlt|optional|laktosefrei|glutenfrei)(?:e[mnrs]?)?"
        + @"|(?:klein|fein|grob|an|vor|kurz|scharf|heiss|kalt|luft|frisch|durch|tief|ein|un|selbst)?(?:ge(?:schnitten|hackt|wuerfelt|raspelt|rieben|braten|kocht|gart|roestet|grillt|wuerzt|raeuchert|froren|trocknet|schaelt|salzen|mahlen|viertelt|teilt|backen|formt|macht|weicht)|paniert|mariniert|fermentiert|aufgetaut|abgetropft|zerkleinert|zerbroeselt|zerkruemelt|halbiert|texturiert|zerteilt)(?:e[mnrs]?)?"
        + @"|(?:wild)?kraeutern?|gewuerze?n?|gemuese|salat|sauce|sosse|dip|marinade|panade|salz|pfeffer|oel|wasser|reis|pommes|beilagen?|zwiebeln?|knoblauch|kartoffeln?|art)\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex NoFoodWordRegex();

    [GeneratedRegex(@"\A(?:vom|von|aus)\z", RegexOptions.CultureInvariant)]
    private static partial Regex OriginWordRegex();

    [GeneratedRegex(@"\A (?:vom|von|aus) (?=[a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex NextOriginRegex();

    [GeneratedRegex(@"\A(?:der|dem|den|einer|einem|eigener|unserem|unserer|meinem) ", RegexOptions.CultureInvariant)]
    private static partial Regex OriginArticleRegex();

    /// <summary>
    /// Where a product comes from or who makes it, never an animal. A compound counts by its last part ("<b>Back</b>ofen").
    /// </summary>
    [GeneratedRegex(
        @"\A(?:[a-z]*(?:grill|rost|blech|block|stueck|spiess|ofen|pfanne|wok|topf|fryer|fritteuse|mikrowelle|toaster|raeucherkammer|rauch|vortag|glas|dose|packung|beutel|becher|kuehlregal|kuehltheke|kuehlschrank|kuehlung|kuehlfach|gefrierfach|gefrierschrank|truhe|tiefkuehler|tiefkuehlung|vorrat|bauernhof|biohof|markt|bioladen|asialaden|hofladen|reformhaus|discounter|herstellung|manufaktur)"
        + @"|hand|gestern|heute|pflanzen|pflanzlich[a-z]*"
        + @"|deutschland|oesterreich|schweiz|italien|frankreich|spanien|holland|niederlanden|belgien|england|daenemark|schweden|polen|europa|eu|asien|china|japan|thailand|usa"
        + @"|taifun|ruegenwalder|alnatura|dmbio|dm|like meat|garden gourmet|beyond|veganz|vivera|lord of tofu|tofutown|viana|wheaty|topas|soto|berief|endori|greenforce|heura|hilcona|iglo|veggyness|vantastic|the vegetarian butcher"
        + @"|migros|coop|rewe|edeka|aldi|lidl|denns|hofer|spar|billa|denner|volg|penny|netto|norma|kaufland|globus|tegut|rossmann)(?![a-z])",
        RegexOptions.CultureInvariant)]
    private static partial Regex NoAnimalRegex();
}
