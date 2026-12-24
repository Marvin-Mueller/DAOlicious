using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Where a purpose ends: "Pouletbrust zum Anbraten mit Speck" is for frying, and the bacon behind it is a food
/// of the line. The parser does the same for the name (<c>ingest/daolicious_ingest/purposes.py</c>); keep the
/// word lists alike.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// What a purpose goes on with: "zum Braten und kurz Frittieren". Only listed words, because a food taken for
    /// one would get lost: "zum Anbraten und Nieren". "Voressen" is a stew.
    /// </summary>
    private const string PurposeVerb =
        "(?!voressen)(?:(?:kurz|leicht|dann|danach|anschlie(?:ß|ss)end|sp(?:ä|ae)ter|nochmals?|auch|gut|scharf|langsam|sanft"
        + "|vorsichtig|kr(?:ä|ae)ftig|d(?:ü|ue)nn|fein|goldbraun|knusprig|direkt|sofort|hei(?:ß|ss)|warm"
        + @"|kalt)\s+)*(?:an|auf|aus|ab|be|ein|unter|(?:ü|ue)ber|ver|vor|mit|nach|zer|zu|um|durch|darüber|fertig"
        + "|heraus)?(?:braten|br(?:ä|ae)teln|br(?:ä|ae)unen|backen|kochen|k(?:ö|oe)cheln|grillen|grillieren|garen"
        + "|toasten|d(?:ü|ue)nsten|d(?:ä|ae)mpfen|r(?:ö|oe)sten|schmoren|schwitzen|sautieren|frittieren|flambieren"
        + "|gratinieren|(?:ü|ue)berbacken|w(?:ä|ae)rmen|erhitzen|k(?:ü|ue)hlen|schmelzen|r(?:ä|ae)uchern|trocknen"
        + "|blanchieren|pochieren|karamell?isieren|tauen|frieren|lagern|bewahren|kneten|rollen|wallen|formen|falten"
        + "|stechen|schneiden|sch(?:ä|ae)len|fetten|buttern|(?:ö|oe)len|pinseln|streichen|spr(?:ü|ue)hen|st(?:ä|ae)uben"
        + "|mehlen|streuen|tr(?:ä|ae)ufeln|kleiden|decken|l(?:ö|oe)schen|gie(?:ß|ss)en|f(?:ü|ue)llen|d(?:ü|ue)nnen"
        + "|runden|feinern|binden|dicken|r(?:ü|ue)hren|mischen|mengen|teilen|l(?:ö|oe)sen|sch(?:ä|ae)umen|tr(?:ä|ae)nken"
        + "|wickeln|spicken|kleben|schlagen|mixen|p(?:ü|ue)rieren|glasieren|legen|weichen|reiben|w(?:ä|ae)lzen"
        + "|ziehen|heben|servieren|richten|reichen|essen|genie(?:ß|ss)en|dippen|tunken|naschen|knabbern|trinken"
        + "|garnieren|verzieren|dekorieren|marinieren|beizen|panieren|w(?:ü|ue)rzen|schmecken|aromatisieren"
        + "|s(?:ü|ue)(?:ß|ss)en|salzen|f(?:ä|ae)rben|einmachen|waschen|sp(?:ü|ue)len|wenden|mitnehmen)";

    /// <summary>"zum Einfetten und für die Form". A bare "Teig" is a food, only "den Teig" is a place.</summary>
    private const string PurposeMore =
        @"(?:(?:etwas|noch|evtl\.?|eventuell|ggf\.?|ein\s+wenig|ein\s+bisschen)\s+)*mehr|f(?:ü|ue)rs?|zum|zur|nach"
        + @"|(?:die|das|den|dem)\s+(?:\w*form|\w*f(?:ö|oe)rmchen|\w*blech|arbeitsfl(?:ä|ae)che|arbeitsplatte"
        + "|(?:brat)?pfanne|topf|(?:teig|kuchen|rand|boden|tisch|grill|h(?:ä|ae)nde))|(?:back)?(?:blech|form|f(?:ö|oe)rmchen)"
        + "|arbeitsfl(?:ä|ae)che|(?:brat)?pfanne|garnitur|garnierung|deko|dekoration|verzierung|belieben|geschmack"
        + "|bedarf|wunsch|gusto|lust|laune";

    /// <summary>"Sauce zum Fleisch oder Fisch": the second dish is what the sauce is for, too.</summary>
    private const string PurposeDish =
        "(?:fleisch|fisch|gefl(?:ü|ue)gel|wild|steaks?|gem(?:ü|ue)se|salat|raclette|fondue)";

    /// <summary>
    /// Behind these a bare "und" may go on with them: "zum Beträufeln von Avocado und Lachs", "zum Servieren ohne
    /// Nüsse und Soja", "zum Grillen z.B. Zucchini und Sellerie".
    /// </summary>
    private const string PurposeListing =
        @"(?<!\w)(?:vo[nm]|ohne|statt|anstatt|anstelle|zum\s+beispiel|z\.?\s?b|bspw|beispielsweise|wie(?!\s+(?:gewohnt"
        + @"|(?:ü|ue)blich|immer))|etwa(?!\s*\d))(?!\w)";

    private const string PurposeAnd =
        @"(?:und|oder|sowie|plus|u\.|bzw\.?|&|\+|ersatzweise|alternativ|wahlweise|inkl\.?|inklusive|samt)";

    private const string PurposeWithFood = @"\smit\s+(?!" + PurposeVerb + @"(?![\w-]))\S";

    private const string PurposeNextFood =
        "(?=" + PurposeWithFood + @"|\s" + PurposeAnd + @"\s+(?!(?:" + PurposeVerb + "|" + PurposeMore + @")(?![\w-]))\S)";

    private const string PurposeNextFoodForSure =
        "(?=" + PurposeWithFood + @"|\s" + PurposeAnd + @"\s+(?:ca\.?\s*)?[\d½¼¾⅓⅔⅛])";

    /// <summary>"zum Beispiel" and "zum Teil" say nothing of what the food is for.</summary>
    private const string PurposeStart = @"(?<!\p{L})zu[mr]\s+(?!(?:beispiel|teil)(?!\p{L}))";

    private const string PurposeThenFood =
        PurposeStart + "(?:(?!" + PurposeDish + @"(?![\w-]))(?:(?!" + PurposeListing + ")[^,()])*?" + PurposeNextFood
        + "|(?>" + PurposeDish + @"(?:\s+(?:und|oder|&)\s+" + PurposeDish + @"(?![\w-]))*)" + PurposeNextFood
        + "|[^,()]*?" + PurposeNextFoodForSure + ")";

    /// <summary>
    /// Interpreted, unlike the other patterns here: the verb list stands in it five times, and compiling the method
    /// generated for that takes 20 to 30 MB of the server's memory at the start.
    /// </summary>
#pragma warning disable SYSLIB1045 // The generated method is what takes the memory.
    private static readonly Regex AsideRegex = new(
        PurposeThenFood + "|" + AsideWord + "[^,()]*|" + ExclusionPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
#pragma warning restore SYSLIB1045
}
