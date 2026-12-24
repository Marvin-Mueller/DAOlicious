using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What stands between a food and the word for what was done with it: "butter <b>in der pfanne</b> gebraten", "butter
/// <b>zu einem teig</b> verknetet". Allow lists on purpose: a word they lack costs an honest "not checked", while a dish
/// or a smoke taken for a place would hide what is in it. The caller asks for known foods first. Ingest only.
/// </summary>
internal static partial class PreparationPhrases
{
    /// <summary>Where, how long or how hot a food is prepared.</summary>
    /// <param name="Food">The text in front of it.</param>
    /// <param name="What">The place without its preposition; empty for a time or a temperature.</param>
    /// <param name="IsHarmless">It is known to add nothing to the food.</param>
    /// <param name="IsCuring">It changes the food like "gepökelt" does, whatever verb stands behind it.</param>
    /// <param name="KeepsTheFood">It says nothing about how a food was cured, unlike "in zucker eingelegt".</param>
    public readonly record struct Circumstance(string Food, string What, bool IsHarmless, bool IsCuring, bool KeepsTheFood);

    /// <summary>The last circumstance a text ends with; null when it ends with none.</summary>
    public static Circumstance? CircumstanceIn(string text)
    {
        if (CircumstanceRegex().Match(text) is not { Success: true } said)
        {
            return null;
        }

        var what = said.Groups["what"].Value;
        return new(text[..said.Index], what, what.Length == 0 || Harmless().IsMatch(what), CuringMedium().IsMatch(said.Value),
            what.Length == 0 || KeepsCured().IsMatch(what));
    }

    /// <summary>A food and what it is worked into or added to ("butter" and "tomaten" of "butter zu tomaten"); null without a "zu".</summary>
    public static (string Food, string Result)? WorkedInto(string text) =>
        WorkedIntoRegex().Match(text) is { Success: true } into ? (text[..into.Index], into.Groups["what"].Value) : null;

    /// <summary>
    /// What is said of a result that is only a form of what goes into it ("glatten" of "einem glatten teig"), or empty; null when it
    /// is none. Some of these words are known as foods.
    /// </summary>
    public static string? ShapeIn(string result) =>
        Shape().Match(result) is { Success: true } shape ? shape.Groups["how"].Value : null;

    private const string Article = @"(?:(?:der|dem|den|die|das|eine[mnrs]?)\s+)?";

    private const string Number = @"(?:\d+(?:[.,]\d+)?(?:\s*[-–]\s*\d+)?|(?:eine\s+)?(?:halbe|dreiviertel)|eine[nr]?|einige|mehrere|wenige|ein\s+paar|zwei|drei|vier|fünf|zehn)";

    [GeneratedRegex(@"(?<=\S)\s+zu\s+(?<what>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex WorkedIntoRegex();

    /// <summary>Forms, doughs, and manners of speaking ("zu gleichen teilen"). A sauce only without a name: "rotweinsauce" holds more.</summary>
    [GeneratedRegex("^" + Article + """
        (?<how>(?:\S+\s+)*?)
        (?:(?:nudel|mürbe|pizza|knet|rühr|kuchen|brot|hefe|strudel|spätzle|vor)?teig(?:e|en|lingen?)?|(?:kartoffel)?(?:pürees?|brei)|mus|streuseln?|bröseln?|krümeln?|masse|schaum|paste
        |creme|kugeln|bällchen|klö(?:ss|ß)en|(?:ei)?schnee|baiser|sauce|so(?:ss|ß)e|mehlschwitze|emulsion|mischung|gemisch|teilen|beginn|anfang|schluss|ende|lange?|stark)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Shape();

    [GeneratedRegex("""
        (?<=\S)\s+(?:
            (?:im|in|ins|am|an|auf|bei|nach|unter|über|vor)\s+(?<what>
        """ + Article + """
            (?:\p{L}+e[mnr]\s+)*\p{L}+)
          | bei\s+(?:(?:ca\.?|etwa)\s+)?\d+(?:\s*[-–]\s*\d+)?\s*(?:°\s*c?|grad(?:\s+celsius)?)
          | (?:(?:ca\.?|etwa|mind\.?|mindestens|weitere|nochmals)\s+)*
        """ + Number + """
            \s*(?:minuten?|min\.?|(?:viertel)?stunden?|std\.?|h|sekunden|sek\.?|tage?n?|nacht|nächte|wochen?)(?:\s+lang)?
        )$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CircumstanceRegex();

    /// <summary>
    /// Places, vessels, times, heat, cuts and manners. Vessels are spelled out where a dish ends the same way ("Gemüsepfanne",
    /// "Eintopf", "Nudelauflauf"). Left out: a can or jar (it changes the rating) and an open fire (smoke).
    /// </summary>
    [GeneratedRegex("^" + Article + """
        (?:\p{L}+e[mnr]\s+)*(?:
            (?:brat|grill|schmor|wok|eisen|gusseisen|stiel|teflon)?pfannen?|(?:koch|schmor|dampf|schnellkoch|dampfkoch|suppen)?topf|töpfen|bräter|wok|kasserolle|kessel|tajine
          | (?:rühr|back|auflauf|metall|glas)?schüssel|(?:auflauf|back|spring|kasten|gratin|muffin)?form(?:en)?|(?:back|ofen)?blech|backpapier|alufolie|frischhaltefolie
          | (?:gefrier|spritz|brat)?beutel|rührbecher|teller|platte|brett|arbeitsfläche|sieb|hand|händen|deckel|seiten?|rand|boden
          | (?:back|umluft|hei(?:ss|ß)luft)?ofen|backrohr|rohr|röhre|mikrowelle|dampfgarer|(?:hei(?:ss|ß)luft)?fritteuse|airfryer|slowcooker|thermomix|(?:stand|hand)?mixer|küchenmaschine|blender|mörser
          | herd|herdplatte|grill|(?:hei(?:ss|ß)en\s+)?wasserbad|(?:salz|koch|leitungs|eis)?wasser|(?:wasser)?dampf|kühlschrank|kühltruhe|gefrierfach|tiefkühler|keller|kälte
          | (?:mittel|rest|ober|unter)?hitze|(?:raum|zimmer|körper)?temperatur|flamme|stufe
          | (?:um|ver)?rühren|wenden|schwenken|schlagen|kneten|zugabe
          | nacht|vortag|vorabend|abend|morgen|tag|ende|anfang|schluss|beginn|voraus|anschluss|zwischenzeit|(?:servieren|backen|braten|kochen|essen|grillen|garen|verzehr|anrichten)
          | geschmack|belieben|bedarf|wunsch|packungsanweisung|packungsangabe|anleitung
          | stück(?:en?|chen)?|ganzen|scheib(?:en|chen)|würfel(?:n|chen)?|streifen|ringen?|spalten|stiften?|hälften|vierteln?|röschen|spiralen|raspeln?|flocken|portionen|etappen
        )$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Harmless();

    /// <summary>Those some list knows as a food or as nothing at all; smoke is in no list and stays open by itself.</summary>
    [GeneratedRegex(@"\s(?:\p{L}*rauch|räucher\p{L}+|smoker|\p{L}*holz|(?:\p{L}+-?)?(?:salz|lake|sole|beize|marinade|essig|sud))$", RegexOptions.CultureInvariant)]
    private static partial Regex CuringMedium();

    [GeneratedRegex(@"(?:^|\s)(?:nacht|kühlschrank|schüssel|beutel|pfanne|ofen|backofen|grill)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeepsCured();
}
