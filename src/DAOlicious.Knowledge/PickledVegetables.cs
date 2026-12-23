using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Vegetables whose name says that they were pickled ("eingelegte rote Zwiebeln", "Randen sauer
/// eingelegt", "Mixed-Pickles"). The histamine list rates them together as "Eingelegtes Gemüse";
/// by the last word they would be rated like the fresh vegetable.
/// </summary>
internal static partial class PickledVegetables
{
    /// <summary>The list's group entry, and the curated swap every pickled vegetable without its own falls back to.</summary>
    internal const string Group = "eingelegtes gemüse";

    private const string Onions = "eingelegte zwiebeln";

    /// <summary>
    /// Only known adjectives may stand next to the vegetable: any other word can be a second food
    /// ("eingelegte Heringe Zwiebeln") whose own rating and swaps must stay.
    /// <c>pickled_vegetables.py</c> knows the same words.
    /// </summary>
    private const string Describing =
        "(?>(?:(?:(?:hell|dunkel)?(?:rot|gelb|gr(?:ü|ue)n|orangen?|violett|schwarz|wei(?:ss|ß)|bunt)"
        + "|gemischt|klein|gro(?:ss|ß)|jung|fein|ganz|halb|halbiert|frisch|zart|dick|d(?:ü|ue)nn|lang|rund"
        + "|knackig|w(?:ü|ue)rzig|pikant|mild|scharf|s(?:ü|ue)(?:ss|ß)|sauer|saur"
        + "|t(?:ü|ue)rkisch|griechisch|italienisch|japanisch|koreanisch|asiatisch"
        + "|gesch(?:ä|ae)lt|geschnitten|gehobelt|gew(?:ü|ue)rfelt|geviertelt|gegrillt|ger(?:ö|oe)stet|gekocht)"
        + @"e[nmrs]?|mini|baby|bio|lila|rosa)\s+)*";

    /// <summary>"Süss-sauer", "mild", "selbst": how it was pickled, uninflected in front of "eingelegt".</summary>
    private const string Pickling =
        @"(?>(?:(?:selbst|selber|hausgemacht|frisch|leicht|mild|scharf|pikant|w(?:ü|ue)rzig|s(?:ü|ue)(?:ss|ß)|sauer|s(?:ü|ue)(?:ss|ß)sauer)(?:\s*-\s*|\s+(?:und\s+)?))*)"
        + "(?:(?:s(?:ü|ue)(?:ss|ß)-?)?sauer|selbst)?";

    /// <summary>Media that pickle. In milk, buttermilk or water a vegetable is only soaked.</summary>
    private const string Medium =
        @"(?:(?:\p{L}+e[mr]|etwas|viel|wenig)\s+)*(?:[^\s,]*(?:essig|essigsud|öl|oel|lake|salz|salzwasser)|marinade|sud)";

    private const string BesideMedium = "(?:zucker|wasser|dill|senf|kr(?:ä|ae)utern?|gew(?:ü|ue)rzen?)";

    private const string InPicklingMedium =
        $@"(?:i[nm]\s+(?:{BesideMedium}\s*(?:,|und|&|\+)\s*)*{Medium}(?:\s*(?:,|und|&|\+)\s*(?:{Medium}|{BesideMedium}))*\s+)?";

    private const string Vegetable = @"[^\s,]*(?<food>(?<onion>zwiebeln?|zwiebelchen|zwiebelringe?|schalotten?)|(?<gherkin>gurken?)|karotten?|m(?:ö|oe)hren?|r(?:ü|ue)ebli|gemüse|"
        + FoodInMedium.VegetablesInVinegar + ")";

    // "Eingelegte Gurken und Zwiebeln": the word in front says it of both.
    [GeneratedRegex($@"^{Describing}{InPicklingMedium}{Pickling}eingelegte[nmrs]?\s+{Describing}{Vegetable}(?:(?:\s*(?:,|&|\+)\s*|\s+(?:und|sowie)\s+){Describing}{Vegetable})*$", RegexOptions.CultureInvariant)]
    private static partial Regex PickledInFront();

    [GeneratedRegex($@"^{Describing}{Vegetable}\s+{Pickling}eingelegt$", RegexOptions.CultureInvariant)]
    private static partial Regex PickledBehind();

    [GeneratedRegex(@"^(?:mixed[\s-]?|mix)pick(?:le|el)s$|^(?:essig|sauer)gemüse$", RegexOptions.CultureInvariant)]
    private static partial Regex MixedPickles();

    internal static bool Names(string canonicalName) => SwapKey(canonicalName) is not null;

    /// <summary>The name whose curated swaps fit the pickled vegetable, or null for any other food.</summary>
    internal static string? SwapKey(string canonicalName)
    {
#pragma warning disable CA1308 // names are compared in lower case by design
        var name = canonicalName.Trim().ToLowerInvariant();
#pragma warning restore CA1308
        if (MixedPickles().IsMatch(name))
        {
            return Group;
        }

        var match = PickledInFront().Match(name) is { Success: true } front ? front : PickledBehind().Match(name);
        return match switch
        {
            { Success: false } => null,
            _ when match.Groups["onion"].Captures.Count == match.Groups["food"].Captures.Count => Onions,
            _ when match.Groups["gherkin"].Captures.Count == match.Groups["food"].Captures.Count => FoodInMedium.PickledGherkin,
            _ => Group,
        };
    }
}
