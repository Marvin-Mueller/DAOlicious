using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What stands between a food and the word for what was done with it: "butter <b>in der pfanne</b> gebraten", "butter
/// <b>zu einem teig</b> verknetet". Allow lists on purpose: a word they lack costs an honest "not checked", while a dish
/// or a smoke taken for a place would hide what is in it. That goes for every word of a phrase: "in <b>geräucherten</b> scheiben"
/// and "zu <b>bolognese</b> sauce" say more than their noun. The caller asks for known foods first. Ingest only.
/// </summary>
internal static partial class PreparationPhrases
{
    /// <summary>What the words of a phrase say beyond its place or shape.</summary>
    /// <param name="Loose">The words that are on no list: a name, a food or anything else.</param>
    /// <param name="States">What it says of the food itself, without its ending ("geräuchert").</param>
    public readonly record struct Said(IReadOnlyList<string> Loose, IReadOnlyList<string> States)
    {
        public bool IsKnown => Loose.Count == 0;
    }

    /// <summary>Where, how long or how hot a food is prepared.</summary>
    /// <param name="Food">The text in front of it.</param>
    /// <param name="What">The place without its preposition; empty for a time or a temperature.</param>
    /// <param name="Words">What its words say; when all are known, the place itself adds nothing to the food.</param>
    /// <param name="IsCuring">It changes the food like "gepökelt" does, whatever verb stands behind it.</param>
    /// <param name="KeepsTheFood">It says nothing about how a food was cured, unlike "in zucker eingelegt".</param>
    public readonly record struct Circumstance(string Food, string What, Said Words, bool IsCuring, bool KeepsTheFood);

    /// <summary>The last circumstance a text ends with; null when it ends with none.</summary>
    public static Circumstance? CircumstanceIn(string text)
    {
        if (CircumstanceRegex().Match(text) is not { Success: true } said)
        {
            return null;
        }

        var what = said.Groups["what"].Value;
        var isTime = what.Length == 0;
        var words = isTime || LowFlame().IsMatch(said.Value.TrimStart()) ? new Said([], []) : SaidBy(Words(what), Harmless());
        return new(text[..said.Index], what, words, CuringMedium().IsMatch(said.Value), isTime || KeepsCured().IsMatch(what));
    }

    /// <summary>A food and what it is worked into or added to ("butter" and "tomaten" of "butter zu tomaten"); null without a "zu".</summary>
    public static (string Food, string Result)? WorkedInto(string text) =>
        WorkedIntoRegex().Match(text) is { Success: true } into ? (text[..into.Index], into.Groups["what"].Value) : null;

    /// <summary>
    /// What is said of a result that is only a form of what goes into it ("glatten" of "einem glatten teig"); null when it is none.
    /// Some of these forms are known as foods.
    /// </summary>
    public static Said? ShapeIn(string result) =>
        Words(result) is [.., var noun] words && Shape().IsMatch(noun) ? SaidBy(words, Shape()) : null;

    /// <summary>Whether the word says how a food was kept or cured in a way no list rates: histamine grows with the time.</summary>
    public static bool IsUnratedState(string word) => UnratedState().IsMatch(word);

    private static string[] Words(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim(','))];

    private static Said SaidBy(string[] words, Regex nouns)
    {
        List<string> loose = [];
        List<string> states = [];
        foreach (var word in words)
        {
            if (PreparationWords.ChangedState(word) is { } state)
            {
                states.Add(state);
            }
            else if (!Plain().IsMatch(word) && !nouns.IsMatch(word))
            {
                loose.Add(word);
            }
        }

        return new(loose, states);
    }

    private const string Preposition = "(?:im|in|ins|am|an|auf|bei|nach|unter|über|vor)";

    private const string TimeUnit = @"(?:minuten?|min\.?|(?:viertel)?stunden?|std\.?|h|sekunden|sek\.?|tage?n?|nacht|nächte|wochen?)";

    private const string Number = @"(?:\d+(?:[.,]\d+)?(?:\s*[-–]\s*\d+)?|(?:eine\s+)?(?:halbe|dreiviertel)|eine[nr]?|einige|mehrere|wenige|ein\s+paar|zwei|drei|vier|fünf|zehn)";

    [GeneratedRegex(@"(?<=\S)\s+zu\s+(?<what>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex WorkedIntoRegex();

    /// <summary>Forms, doughs, and manners of speaking ("zu gleichen teilen"). A sauce only without a name: "rotweinsauce" holds more.</summary>
    [GeneratedRegex("""
        ^(?:(?:nudel|mürbe|pizza|knet|rühr|kuchen|brot|hefe|strudel|spätzle|vor)?teig(?:e|en|lingen?)?|(?:kartoffel)?(?:pürees?|brei)|mus|streuseln?|bröseln?|krümeln?|masse|schaum|paste
        |creme|kugeln|bällchen|klö(?:ss|ß)en|(?:ei)?schnee|baiser|sauce|so(?:ss|ß)e|mehlschwitze|emulsion|mischung|gemisch|teilen|beginn|anfang|schluss|ende|lange?|stark)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Shape();

    /// <summary>
    /// What every phrase may say: articles, amounts and adjectives of size, texture and heat. A participle is spelled out too,
    /// because its form says nothing about what it hides ("geselcht", "getrüffelt").
    /// </summary>
    [GeneratedRegex("""
        ^(?:der|dem|den|die|das|eine[mnrs]?|jede[mnrs]?|beide[mnrs]?|etwas|wenig|viel|sehr|ganz|nicht|zu|möglichst|ca\.?|etwa|circa|mind\.?|mindestens|je|pro|und|oder|&|bzw\.?|paar
          | \d+(?:[.,]\d+)?(?:[-–x]\d+(?:[.,]\d+)?)?|[-–x]|½|zwei|drei|vier|fünf|sechs|acht|zehn|cm|mm|zentimeter|millimeter|grad|°c?|celsius|watt
          | (?:glatt|cremig|homogen|geschmeidig|sämig|luftig|locker|schaumig|fest|steif|weich|zart|zäh|flüssig|dickflüssig|zähflüssig|streichfähig|formbar|krümelig|bröselig|körnig|klumpenfrei|elastisch
            |klebrig|glänzend|einheitlich|gleichmä(?:ss|ß)ig|kompakt|knusprig|kross|goldbraun|goldgelb|hellbraun|hell|dunkel|dick|dünn|hauchdünn|(?:finger|daumen|messerrücken)dick|fein|grob|gro(?:ss|ß)
            |mittelgro(?:ss|ß)|gleichgro(?:ss|ß)|walnu(?:ss|ß)gro(?:ss|ß)|klein|breit|schmal|lang|kurz|länglich|rund|oval|eckig|flach|tief|hoh|hoch|niedrig|schräg|quer|längs|mundgerecht|bissgerecht|gleich|halb|einzeln|ganz
            |hei(?:ss|ß)|warm|lauwarm|handwarm|kalt|eiskalt|kühl|schwach|stark|mittler|mittel|mä(?:ss|ß)ig|gering|leicht|sanft|mild|voll|reichlich|viel|wenig|kochend|siedend|köchelnd|simmernd|sprudelnd|flie(?:ss|ß)end|laufend
            |ständig|stetig|gelegentlich|mehrmalig|häufig|kräftig|vorsichtig|schwer|passend|geeignet|geschlossen|zugedeckt|abgedeckt|verschlossen|verschlie(?:ss|ß)bar|sauber|separat|extra|ander|zweit|erst|letzt|restlich|übrig|eigen
            |beschichtet|antihaftbeschichtet|ofenfest|feuerfest|hitzebeständig|gusseisern|eisern|fettfrei|(?:ein)?gefettet|gebuttert|ausgebuttert|(?:ein)?geölt|bemehlt|ausgelegt|vorbereitet|vorgeheizt|vorgewärmt|aufgeheizt|erhitzt|erwärmt
            |gesalzen|gewürzt|geschnitten|gewürfelt|gehackt|gehobelt|gerieben|verrührt|gerührt|geschlagen|aufgeschlagen|gemischt|püriert)(?:e[mnrs]?)?)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Plain();

    /// <summary>From the last preposition on, whatever stands behind it: <see cref="SaidBy"/> judges the words.</summary>
    [GeneratedRegex(@"(?<=\S)\s+(?:" + Preposition + @"\s+(?<what>(?:(?!(?:" + Preposition + @"|zu)\s)\S+\s+)*\S+)"
        + @"|bei\s+(?:(?:ca\.?|etwa)\s+)?\d+(?:\s*[-–]\s*\d+)?\s*(?:°\s*c?|grad(?:\s+celsius)?)"
        + @"|(?:(?:ca\.?|etwa|mind\.?|mindestens|weitere|nochmals)\s+)*" + Number + @"\s*" + TimeUnit + @"(?:\s+lang)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex CircumstanceRegex();

    /// <summary>
    /// Places, vessels, times, heat, cuts and manners. Vessels are spelled out where a dish ends the same way ("Gemüsepfanne",
    /// "Eintopf", "Nudelauflauf"). Left out: a can or jar (it changes the rating) and an open fire (smoke).
    /// </summary>
    [GeneratedRegex("""
        ^(?:
            (?:brat|grill|schmor|wok|eisen|gusseisen|stiel|teflon)?pfannen?|(?:koch|schmor|dampf|schnellkoch|dampfkoch|suppen)?topf|töpfen|bräter|wok|kasserolle|kessel|tajine
          | (?:rühr|back|auflauf|metall|glas)?schüssel|(?:auflauf|back|spring|kasten|gratin|muffin)?form(?:en)?|(?:back|ofen)?blech|backpapier|alufolie|frischhaltefolie
          | (?:gefrier|spritz|brat)?beutel|rührbecher|teller|platte|brett|arbeitsfläche|sieb|hand|händen|deckel|seiten?|rand|boden
          | (?:back|umluft|hei(?:ss|ß)luft)?ofen|backrohr|rohr|röhre|mikrowelle|dampfgarer|(?:hei(?:ss|ß)luft)?fritteuse|airfryer|slowcooker|thermomix|(?:stand|hand)?mixer|küchenmaschine|blender|mörser
          | herd|herdplatte|grill|wasserbad|(?:salz|koch|leitungs|eis)?wasser|(?:wasser)?dampf|kühlschrank|kühltruhe|gefrierfach|tiefkühler|keller|kälte
          | (?:mittel|rest|ober|unter|ober-/unter)?hitze|umluft|(?:raum|zimmer|körper)?temperatur|stufe
          | (?:um|ver)?rühren|wenden|schwenken|schlagen|kneten|zugabe
          | nacht|vortag|vorabend|abend|morgen|tag|ende|anfang|schluss|beginn|voraus|anschluss|zwischenzeit|(?:servieren|backen|braten|kochen|essen|grillen|garen|verzehr|anrichten)
          | geschmack|belieben|bedarf|wunsch|packungsanweisung|packungsangabe|anleitung
          | stück(?:en?|chen)?|ganzen|scheib(?:en|chen)|würfel(?:n|chen)?|streifen|ringen?|spalten|stiften?|hälften|vierteln?|röschen|spiralen|raspeln?|flocken|portionen|etappen|besten|liebsten|
        """ + TimeUnit + """
        )$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Harmless();

    /// <summary>A flame is a heat only where its size says so: over an open one food is smoked.</summary>
    [GeneratedRegex(@"^(?:bei|auf)\s+(?:sehr\s+|ganz\s+)?(?:klein|mittler|gro(?:ss|ß)|niedrig|schwach|gering|stark|hoh|halb)e[mnr]\s+flamme$", RegexOptions.CultureInvariant)]
    private static partial Regex LowFlame();

    [GeneratedRegex("^(?:gelagert|abgelagert|eingelagert|aufbewahrt|abgehangen|geselcht|gesurt)$", RegexOptions.CultureInvariant)]
    private static partial Regex UnratedState();

    /// <summary>Those some list knows as a food or as nothing at all; smoke is in no list and stays open by itself.</summary>
    [GeneratedRegex(@"\s(?:\p{L}*rauch|räucher\p{L}+|smoker|\p{L}*holz|(?:\p{L}+-?)?(?:salz|lake|sole|beize|marinade|essig|sud))$", RegexOptions.CultureInvariant)]
    private static partial Regex CuringMedium();

    [GeneratedRegex(@"(?:^|\s)(?:nacht|kühlschrank|schüssel|beutel|pfanne|ofen|backofen|grill)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeepsCured();
}
