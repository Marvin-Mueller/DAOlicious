using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for names that borrow the word of a food they do not hold [BNA]: "Erdnuss-Butter" has no milk,
/// "Bier-Hefe" and "Kirsch-Essig" no alcohol, "Karotten-Gravlax" no fish. Joined, traits.json knows them;
/// written with a hyphen, their parts read as foods of their own. A dash with a space separates two foods.
/// </summary>
internal static partial class BorrowedNames
{
    /// <summary>What a carrot cured like salmon reads as: the carrot, in a marinade nobody rated.</summary>
    private const string CuredCarrot = "karottenbeize";

    /// <summary>
    /// "Erdnuss-Butterkekse" are butter biscuits. Written apart, a capital starts a new word that may belong to
    /// the butter ("Erdnuss Butter Kekse"). Other nuts stay: "Walnuss-Butter" is as often butter with walnuts.
    /// </summary>
    [GeneratedRegex(@"(?<nut>erdnu(?:ss|ß))(?:-butter(?!\p{L})|\x20butter(?!\p{L}|-|\x20(?-i:\p{Lu})))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PeanutButter();

    [GeneratedRegex(@"(?<front>kakao)-(?<food>butter)(?![\p{L}-])|(?<front>bier)-(?<food>hefe)(?!teig|geb(?:ä|ae)ck)|(?<front>ochsenherz)-(?<food>kohl)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HyphenatedFood();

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
        @"(?<!\p{L})(?:karotten?|m(?:ö|oe)hren?|r(?:ü|ue)ebli)(?:-?(?:gravlax|gravad-?lax|graved-?lachs)|(?:r(?:ä|ae)ucher)?lachs)(?![\p{L}-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CarrotSalmon();

    /// <summary>"Ochsenherz" next to the word tomato is its variety; alone it may be the heart of an ox.</summary>
    [GeneratedRegex(
        @"(?<!\p{L})ochsenherz(?:en)?[-\x20]?(?=(?:fleisch)?tomaten?(?!\p{L}))|(?<=(?<!\p{L})tomaten?(?:,?\x20|,?\x20?\(?(?:(?:z\.?\x20?b\.?|sorte|am\x20besten)\x20)?))ochsenherz(?![\p{L}-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TomatoVariety();

    /// <summary>"Nussbutter" is browned butter and no part of this.</summary>
    [GeneratedRegex(
        @"(?<paste>erdnuss|erdnuß|cashew(?:nuss)?|mandel|haselnuss)-?butter(?!\p{L})|(?<nut>walnuss|baumnuss|pistazie|pekannuss)n?-?butter(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NutButter();

    /// <summary>Flakes, tablets and powder are the dried yeast itself; an extract is rated like any yeast extract.</summary>
    [GeneratedRegex(@"bierhefe-?(?:(?:flocken?|tabletten?|pulver)(?!\p{L})|(?<extract>extrakt))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BrewersYeastProduct();

    public static string Respell(string text) =>
        TomatoVariety().Replace(CarrotSalmon().Replace(CherryFood().Replace(HyphenatedFood().Replace(PeanutButter().Replace(
            text, "${nut}butter"), "${front}${food}"), "kirsch"), CuredCarrot), string.Empty);

    /// <summary>The name as the histamine list knows it: a nut butter is rated as the nut, not as butter.</summary>
    public static string AsListed(string name) =>
        BrewersYeastProduct().Replace(
            NutButter().Replace(
                Respell(TraitMatcher.WithPlainHyphens(name)),
                m => m.Groups["paste"].Success ? m.Groups["paste"].Value + "mus" : m.Groups["nut"].Value),
            m => m.Groups["extract"].Success ? "hefeextrakt" : "bierhefe");
}
