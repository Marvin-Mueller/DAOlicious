using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Lachs <b>aus Norwegen</b>", "Tomaten <b>aus der Region</b>": where a food is from, how it was grown or what it was
/// heated in. That leaves its rating alone. An allow list on purpose: behind an "aus" can also stand what makes another food of
/// it ("aus dem Rauch", "aus dem Fass", "aus der Marinade"), and a country missing here only costs an honest "not checked".
/// </summary>
internal static partial class Origins
{
    private const string Countries =
        "afrika|(?:ä|ae)gypten|albanien|algerien|amerika|argentinien|asien|australien|bangladesch|belgien|bolivien|bosnien|brasilien|bulgarien|chile|china"
        + "|costa rica|d(?:ä|ae)nemark|deutschland|ecuador|england|estland|europa|finnland|frankreich|georgien|ghana|griechenland|gro(?:ß|ss)britannien|gr(?:ö|oe)nland"
        + "|indien|indonesien|irland|island|israel|italien|japan|kanada|kenia|kolumbien|korea|kroatien|lettland|liechtenstein|litauen|luxemburg|marokko|mazedonien"
        + "|mexiko|montenegro|neuseeland|nigeria|norwegen|(?:ö|oe)sterreich|pakistan|peru|polen|portugal|rum(?:ä|ae)nien|russland|schottland|schweden|senegal"
        + "|serbien|slowakei|slowenien|spanien|sri lanka|s(?:ü|ue)dafrika|taiwan|thailand|tschechien|tunesien|ungarn|uruguay|usa|vietnam|zypern";

    private const string Regions =
        "alaska|andalusien|apulien|baden|bayern|brandenburg|graub(?:ü|ue)nden|hessen|holland|kalabrien|kalifornien|kampanien|katalonien|kreta|mallorca"
        + "|niedersachsen|sachsen|sardinien|sizilien|s(?:ü|ue)dtirol|tirol|th(?:ü|ue)ringen|(?:ü|ue)bersee|valencia|westfalen";

    /// <summary>Places that are named with their article.</summary>
    private const string Places =
        "schweiz|t(?:ü|ue)rkei|ukraine|slowakei|niederlanden|usa|provence|bretagne|normandie|toskana|steiermark|pfalz|lombardei|emilia romagna"
        + "|region|heimat|n(?:ä|ae)he|umgebung|nachbarschaft|gegend|allg(?:ä|ae)u|schwarzwald|wallis|tessin|elsass|spreewald|piemont|burgund|alpen"
        + "|atlantik|pazifik|nordsee|ostsee|mittelmeer|bodensee|meer|garten|gew(?:ä|ae)chshaus|supermarkt|hofladen|bioladen|vorrat"
        + "|(?:back)?ofen|pfanne|topf|wok|backr(?:ö|oe)hre|mikrowelle|airfryer|hei(?:ß|ss)luftfritteuse";

    private const string HowGrown =
        "kontrolliert|biologisch|(?:ö|oe)kologisch|eigen|regional|lokal|heimisch|einheimisch|nachhaltig|konventionell|artgerecht|integriert|zertifiziert|fair";

    private const string Grown =
        @"(?:\p{L}+-?)?(?:anbau|haltung|landwirtschaft|aufzucht|aquakultur|wildfang)|fischerei|fischfang|garten|zucht|erzeugung|fairem handel";

    /// <summary>The text without its origins.</summary>
    public static string Without(string text) => Origin().Replace(text, string.Empty);

    [GeneratedRegex(
        @"\s+aus\s+(?:(?:(?:s(?:ü|ue)d|nord|ost|west|mittel)-?)?(?:" + Countries + ")|" + Regions + @"|de[rmn]\s+(?:" + Places + ")"
        + @"|(?:(?:der|dem|einem|einer)\s+)?(?:(?:" + HowGrown + @")(?:e[rmn])?\s+)*(?:" + Grown + @"))(?![\p{L}-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Origin();
}
