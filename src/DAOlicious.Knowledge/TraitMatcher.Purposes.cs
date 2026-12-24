using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Where a purpose ends: "Pouletbrust zum Anbraten mit Speck" is for frying, and the bacon behind it is a food
/// of the line. The parser does the same for the name (<c>ingest/daolicious_ingest/purposes.py</c>); keep the
/// two word lists alike.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// What a purpose goes on with: "zum Braten und Frittieren". Only listed words, because a food taken for one
    /// would get lost: "zum Anbraten und Nieren".
    /// </summary>
    private const string PurposeVerb =
        "(?:an|auf|aus|ab|be|ein|unter|(?:ü|ue)ber|ver|vor|mit|nach|zer|durch|darüber|fertig|heraus)?"
        + "(?:braten|br(?:ä|ae)teln|backen|kochen|grillen|grillieren|garen|d(?:ü|ue)nsten|d(?:ä|ae)mpfen|r(?:ö|oe)sten"
        + "|schmoren|frittieren|flambieren|gratinieren|(?:ü|ue)berbacken|w(?:ä|ae)rmen|erhitzen|k(?:ü|ue)hlen"
        + "|kneten|rollen|formen|fetten|(?:ö|oe)len|pinseln|streichen|st(?:ä|ae)uben|streuen|tr(?:ä|ae)ufeln"
        + "|l(?:ö|oe)schen|gie(?:ß|ss)en|f(?:ü|ue)llen|d(?:ü|ue)nnen|runden|feinern|binden|r(?:ü|ue)hren|mischen"
        + "|schlagen|mixen|p(?:ü|ue)rieren|glasieren|legen|weichen|reiben|w(?:ä|ae)lzen|ziehen|heben"
        + "|servieren|reichen|essen|genie(?:ß|ss)en|dippen|tunken|naschen|knabbern|trinken|garnieren|verzieren"
        + "|dekorieren|marinieren|beizen|panieren|w(?:ü|ue)rzen|schmecken|s(?:ü|ue)(?:ß|ss)en|salzen|einmachen"
        + "|waschen|sp(?:ü|ue)len|wenden|mitnehmen)";

    /// <summary>"zum Beispiel" and "zum Teil" say nothing of what the food is for.</summary>
    private const string PurposeThenFood =
        @"(?<![\p{L}])zu[mr](?![\p{L}])(?!\s+(?:beispiel|teil)(?![\p{L}]))[^,()]*?(?=\s(?:mit\s+(?!" + PurposeVerb + @"(?![\p{L}]))"
        + @"|(?:und|oder|sowie|plus|u\.|bzw\.?|&|\+)\s+(?!(?:" + PurposeVerb + @"|zu[mr])(?![\p{L}])))\S)";

    [GeneratedRegex(PurposeThenFood + "|" + AsideWord + "[^,()]*|" + ExclusionPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AsideRegex();
}
