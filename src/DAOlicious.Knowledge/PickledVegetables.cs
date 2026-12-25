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

    /// <summary>The traits.json entry of a pickled mixture nobody named.</summary>
    private const string Mixture = "einlegegemüse";

    private const string Onions = "eingelegte zwiebeln";

    /// <summary>
    /// Only known adjectives may stand next to the vegetable: any other word can be a second food
    /// ("eingelegte Heringe Zwiebeln") whose own rating and swaps must stay.
    /// <c>pickled_patterns.py</c> knows the same words.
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
        @"(?:(?:\p{L}+e[mr]|etwas|viel|wenig)\s+)*(?:[^\s,]*(?:essig(?:essenz|sud)?|öl|oel|lake|salz|salzwasser)|marinade|sud)";

    private const string BesideMedium = "(?:zucker|wasser|dill|senf|kr(?:ä|ae)utern?|gew(?:ü|ue)rzen?)";

    private const string InPicklingMedium =
        $@"(?:i[nm]\s+(?:{BesideMedium}\s*(?:,|und|&|\+)\s*)*{Medium}(?:\s*(?:,|und|&|\+)\s*(?:{Medium}|{BesideMedium}))*\s+)?";

    /// <summary>The shared list has the onions too; read twice, the time for a line of joined onions doubles with each one.</summary>
    private const string Vegetable = @"[^\s,]*(?<food>(?<onion>zwiebeln?|zwiebelchen|zwiebelringe?|schalotten?)|(?<gherkin>gurken?)|karotten?|m(?:ö|oe)hren?|r(?:ü|ue)ebli|(?<mixture>gem(?:ü|ue)se)|(?!zwiebel)(?:"
        + FoodInMedium.VegetablesInVinegar + "))";

    // "Eingelegte Gurken und Zwiebeln": the word in front says it of both, or each has its own.
    [GeneratedRegex($@"^{Describing}{InPicklingMedium}{Pickling}eingelegte[nmrs]?\s+{Describing}{Vegetable}(?:(?:\s*(?:,|&|\+)\s*|\s+(?:und|sowie)\s+)(?:eingelegte[nmrs]?\s+)?{Describing}{Vegetable})*$", RegexOptions.CultureInvariant)]
    private static partial Regex PickledInFront();

    [GeneratedRegex($@"^{Describing}{Vegetable}\s+{Pickling}eingelegt$", RegexOptions.CultureInvariant)]
    private static partial Regex PickledBehind();

    [GeneratedRegex(@"^(?:mixed[\s-]?|mix)pick(?:le|el)s$|^(?:essig|sauer)gem(?:ü|ue)se$", RegexOptions.CultureInvariant)]
    private static partial Regex MixedPickles();

    private const string WordStart = @"(?<![\p{L}-])";
    private const string WordEnd = @"(?![\p{L}-])";

    [GeneratedRegex($@"{WordStart}eingelegte[nmrs]?\s+{Describing}{Vegetable}(?:(?:\s*(?:,|&|\+)\s*|\s+(?:und|sowie)\s+){Describing}{Vegetable})*{WordEnd}|{WordStart}{Vegetable}\s+{Pickling}eingelegt{WordEnd}"
        + $@"|{WordStart}(?<mixture>(?:mixed[\s-]?|mix)pick(?:le|el)s|(?:essig|sauer)gem(?:ü|ue)se){WordEnd}", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex PickledAnywhere();

    /// <summary>A vinegar of no known kind; "Apfel Essig" names one.</summary>
    [GeneratedRegex($@"(?<=(?:{WordStart}(?:i[nm]|mit|und|oder|etwas|viel|wenig|ml|cl|dl|l|el|tl)|\p{{L}}e[mr])\s+|[,&+/(\d]\s*)essig{WordEnd}", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex BareVinegar();

    /// <summary>
    /// The text as traits.json knows it: its entries for gherkins, unnamed mixtures and bare vinegar
    /// match other spellings, and without them what the pickle may hold (mustard, celery, sulphites) gets lost.
    /// </summary>
    internal static string Respell(string text)
    {
        var laidIn = text.Contains("eingelegt", StringComparison.OrdinalIgnoreCase);
        if (!laidIn && !text.Contains("pick", StringComparison.OrdinalIgnoreCase) && !text.Contains("gem", StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        var respelled = PickledAnywhere().Replace(text, match =>
        {
            var line = match.Value;
            foreach (var word in match.Groups["gherkin"].Captures.Concat(match.Groups["mixture"].Captures).OrderByDescending(c => c.Index))
            {
                var at = word.Index - match.Index;
                // The mixture keeps its own word: "Suppengemüse" says more than that it is one.
                line = word.Value.StartsWith("gurke", StringComparison.OrdinalIgnoreCase)
                    ? line.Remove(at, word.Length).Insert(at, FoodInMedium.PickledGherkin)
                    : line.Insert(at + word.Length, " " + Mixture);
            }

            return line;
        });
        return laidIn ? BareVinegar().Replace(respelled, "weinessig") : respelled;
    }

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
