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
    /// Only adjectives may stand next to the vegetable: any other word can be a second food
    /// ("eingelegte Matjes Zwiebeln") whose own rating and swaps must stay. Foods end in "-er", "-es"
    /// and "-en" too ("Ingwer", "Matjes", "Sardellen"), so those endings need a known adjective.
    /// </summary>
    private const string Describing =
        @"(?>(?:\p{L}+e|(?:rot|gelb|grün|orange|violett|schwarz|wei(?:ss|ß)|bunt|gemischt|klein|gro(?:ss|ß)|jung|fein|ganz|halb|mild|scharf|sü(?:ss|ß)|sauer|saur)e[nmrs]"
        + @"|mini|baby|bio)\s+)*";

    /// <summary>"Süss-sauer", "mild", "selbst": how it was pickled, uninflected in front of "eingelegt".</summary>
    private const string Pickling = @"(?>(?:(?:selbst|selber|hausgemacht|frisch|leicht|mild|scharf|pikant|würzig|sü(?:ss|ß)|sauer|süßsauer|süsssauer)(?:\s*-\s*|\s+))*)(?:(?:sü(?:ss|ß)-?)?sauer)?";

    /// <summary>Media that pickle. In milk, buttermilk or water a vegetable is only soaked.</summary>
    private const string InPicklingMedium = @"(?:in\s+[^\s,]*(?:essig|essigsud|öl|lake)\s+)?";

    private const string Vegetable = @"[^\s,]*(?:(?<onion>zwiebeln?|zwiebelchen|zwiebelringe?|schalotten?)|(?<gherkin>gurken?)|karotten?|möhren?|rüebli|gemüse|"
        + FoodInMedium.VegetablesInVinegar + ")";

    [GeneratedRegex($@"^{Describing}{InPicklingMedium}{Pickling}eingelegte[nmrs]?\s+{Describing}{Vegetable}$", RegexOptions.CultureInvariant)]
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
            _ when match.Groups["onion"].Success => Onions,
            _ when match.Groups["gherkin"].Success => FoodInMedium.PickledGherkin,
            _ => Group,
        };
    }
}
