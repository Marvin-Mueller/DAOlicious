using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for names that borrow the word of a food they do not hold [BNA]: "Erdnuss-Butter" has no milk,
/// "Bier-Hefe" and "Kirsch-Essig" no alcohol, "Karotten-Gravlax" no fish. Joined, traits.json knows them;
/// written with a hyphen, their parts read as foods of their own. A dash with a space separates two foods.
/// </summary>
internal static partial class BorrowedNames
{
    /// <summary>What a carrot cured like salmon reads as: the carrot in its marinade, an entry of its own in traits.json.</summary>
    private const string CuredCarrot = "karottenbeize";

    /// <summary>
    /// "Erdnuss-Butterkekse" are butter biscuits. Written apart, a capital starts a new word that may belong to
    /// the butter ("Erdnuss Butter Kekse"). Other nuts stay: "Walnuss-Butter" is as often butter with walnuts.
    /// </summary>
    [GeneratedRegex(@"(?<nut>erdnu(?:ss|ß))(?:-butter(?!\p{L})|\x20butter(?!\p{L}|-|\x20(?-i:\p{Lu})))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PeanutButter();

    /// <summary>
    /// With a space only the cabbage is one food for sure: "Kakao Butter" may be cocoa and butter, so its milk stays,
    /// although the shelf (borrowed_names.py) reads one food.
    /// </summary>
    [GeneratedRegex(@"(?<front>kakao)-(?<food>butter)(?![\p{L}-])|(?<front>ochsenherz)[-\x20](?<food>kohl)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HyphenatedFood();

    /// <summary>What brewer's yeast reads as, so that the entry "bier" does not see it.</summary>
    private const string BrewersYeast = "brauhefe";

    /// <summary>
    /// The yeast alone or in the forms it is sold in, with nothing behind it but a state, punctuation or a connecting
    /// word. In front of any other word the beer stays, in every spelling: "Bierhefeweizen" and "Bierhefe Weisse" are
    /// beers, and a "Bier-Hefe-Teig" is made with it. "Bier Hefe" may be two foods. An extract is rated like any yeast
    /// extract.
    /// </summary>
    [GeneratedRegex(
        @"bier-?hefe(?:[-\s]?(?:flocken?|tabletten?|tabs?|kapseln?|drag(?:e|é)es?|granulat|w(?:ü|ue)rfel|pulver|(?<extract>extra[kc]t)))?(?![\p{L}-])" +
        @"(?=(?:\s+(?:frisch|trocken|getrocknet|gemahlen|zerbr(?:ö|oe)selt|zerkr(?:ü|ue)melt|aufgel(?:ö|oe)st|inaktiv|aktiv|entbittert|vegan|bio|optional)(?![\p{L}-]))*" +
        @"(?:\s*(?:$|[^\p{L}\s-])|\s+-\s|\s+(?:und|oder|bzw|sowie|plus|mit|ohne|in|im|aus|als|zum|zur|f(?:ü|ue)r|nach|von|vom|statt|evtl|eventuell)(?![\p{L}-])))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BrewersYeastName();

    /// <summary>
    /// "Kirsch" alone is the spirit, and a cake, a cream or a chocolate named after it often holds it. These foods
    /// are made of the fruit.
    /// </summary>
    [GeneratedRegex(
        @"(?<!\p{L})kirsch[-\x20](?=(?:essig|balsam(?:ico|essig)|saft|nektar|sirup|marmelade|konfit(?:ü|ue)re|gelee|mus|kompott|chutney|jogh?urt|quark|tomaten?|paprikas?|pflaumen?)(?![\p{L}-]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CherryFood();

    /// <summary>
    /// Only the names that always mean the carrot: "Karotten-Lachs" may be two foods, and "Randen-Gravlax" is
    /// salmon cured with beetroot. With more behind it ("Karotten-Gravlax-Quiche") the fish stays too.
    /// </summary>
    [GeneratedRegex(
        @"(?<!\p{L})(?:karotten?|m(?:ö|oe)hren?|r(?:ü|ue)e?bli)(?:-?(?:gravlax|gravad-?lax|graved-?lachs)|(?:r(?:ä|ae)ucher)?lachs)(?![\p{L}-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CarrotSalmon();

    /// <summary>
    /// "Ochsenherz" alone may be the heart of an ox. In front of the word tomato, or behind it in the same food, it is
    /// the variety: "Tomaten (z. B. Roma oder Ochsenherz)". Behind "und" or "mit" it may be a second food again.
    /// </summary>
    [GeneratedRegex(
        @"(?<!\p{L})ochsenherz(?:en)?[-\x20]?(?=(?:fleisch)?tomat|\p{L}+tomaten?(?!\p{L}))|(?<!\p{L})ochsenherz(?:en)?(?![\p{L}-])(?<=tomaten?(?!\p{L})(?:(?!\x20(?:und|mit|plus|sowie|in)\x20)[^+&;\d]){1,40}?ochsenherz(?:en)?)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TomatoVariety();

    /// <summary>"Strauchtomaten oder Ochsenherz" is a choice of varieties, not of two foods. Split, the second would be the heart.</summary>
    [GeneratedRegex(@"^(?:\p{L}+\x20)?[\p{L}-]*tomaten?(?=\x20oder\x20ochsenherz(?:en)?$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TomatoVarietyChoice();

    /// <summary>Read first: the names below only know the plain word, and "Ochsenherztomätchen" is no entry of its own.</summary>
    [GeneratedRegex(@"tom(?:ä|ae)tchen", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SmallTomatoes();

    /// <summary>"Nussbutter" is browned butter and no part of this.</summary>
    [GeneratedRegex(
        @"(?<paste>erdnuss|erdnuß|cashew(?:nuss)?|mandel|haselnuss)-?butter(?!\p{L})|(?<nut>walnuss|baumnuss|pistazie|pekannuss)n?-?butter(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NutButter();

    public static bool IsOneTomato(string name) => VarietyChoice(name).Success;

    private static Match VarietyChoice(string name) => TomatoVarietyChoice().Match(SmallTomatoes().Replace(name, "tomaten"));

    public static string Respell(string text)
    {
        text = SmallTomatoes().Replace(text, "tomaten");
        text = PeanutButter().Replace(text, "${nut}butter");
        text = HyphenatedFood().Replace(text, "${front}${food}");
        text = BrewersYeastName().Replace(text, m => m.Groups["extract"].Success ? BrewersYeast + "extrakt" : BrewersYeast);
        text = CherryFood().Replace(text, "kirsch");
        text = CarrotSalmon().Replace(text, CuredCarrot);
        return TomatoVariety().Replace(text, string.Empty);
    }

    /// <summary>The name as the histamine list knows it: a nut butter is rated as the nut, not as butter.</summary>
    public static string AsListed(string name) =>
        NutButter().Replace(
                Respell(TraitMatcher.WithPlainHyphens(VarietyChoice(name) is { Success: true } tomato ? tomato.Value : name)),
                m => m.Groups["paste"].Success ? m.Groups["paste"].Value + "mus" : m.Groups["nut"].Value)
            .Replace(BrewersYeast + "extrakt", "hefeextrakt", StringComparison.Ordinal)
            .Replace(BrewersYeast, "bierhefe", StringComparison.Ordinal);
}
