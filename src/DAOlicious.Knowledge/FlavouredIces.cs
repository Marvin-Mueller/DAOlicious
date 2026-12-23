using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Ice cream named after its flavour [ICE]: "Erdbeereis" reads "erdbeerfruchteis", so it may hold milk and egg
/// like any "Fruchteis" and the strawberry still counts. "Eis" alone may be ice cubes, and most words that end
/// in "eis" are no ice at all ("Reis", "Mais"), so only listed flavours are read. What is left out: sorbet and
/// "Wassereis" (no milk), and "Eiswürfel", "Eistee" behind a fruit. A space joins only a fruit in the form
/// that stands in front of another word ("Zitronen Eis"): "Minze Eis" and "Rum Eis" are drinks with ice.
/// </summary>
internal static partial class FlavouredIces
{
    [GeneratedRegex(
        @"(?<front>(?:(?<=\p{L})beer(?:en)?|beeren|fr(?:u|ü|ue)chte?|kirsch(?:en)?|mango|maracuja|passionsfrucht|ananas|bananen|zitronen|limetten|limonen" +
        @"|orangen|mandarinen|clementinen|klementinen|grapefruit|pfirsich|aprikosen|marillen|nektarinen|apfel|birnen|quitten|pflaumen|zwetschgen" +
        @"|rhabarber|melonen|kiwi|feigen|granatapfel|trauben|holunder|cassis|litschi|guaven|papaya|dattel)(?:-|\s)?" +
        @"|(?:kaffee|espresso|cappuccino|mokka|tiramisu|karamell?|caramel|toffee|nougat|cookies?|pfefferminz|minz|zimt|malaga|amarena|rosinen" +
        @"|honig|ingwer|matcha|lebkuchen|marzipan|krokant|eierlikör|eierlikoer|mohn|lavendel)-?)" +
        @"eis(?=(?:-|s?(?:kugel|becher|torte|kuchen|pulver)|$|[^\p{L}-]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    [GeneratedRegex(@"(?<!\p{L})(?<kind>stracciatella|spaghetti)(?:-|\s)?eis(?=(?:-|s?(?:kugel|becher|torte|kuchen)|$|[^\p{L}-]))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MilkIce();

    public static string Respell(string text) =>
        MilkIce().Replace(Name().Replace(text, "${front}fruchteis"), "${kind}eis");
}
