using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>Millet and buckwheat in the name of a dish, bread or pasta ("Hirse Bratlinge", "Brot mit Buchweizen").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Plain rice replaces the grain, not the patties made of it, so a line that names a dish gets no swap for
    /// the grain alone. An unknown noun behind the grain counts as a dish: a missing swap is the strict side.
    /// The amounts and brackets are only in the line as written; the name decides when that has other words ("millet patties").
    /// </summary>
    private static bool IsGrainOfADish(TraitEntry source, string canonicalName, string line)
    {
        if (!IsMilletOrBuckwheat(source))
        {
            return false;
        }

        var text = GrainWord().IsMatch(line) ? line : canonicalName;
        return MadeWithGrain().IsMatch(text) || GrainWord().Matches(text).Any(g =>
            (g.Groups["tail"].Value is { Length: > 0 } tail && !FormOfTheGrain().IsMatch(tail)) || IsNamedOn(text, g.Index + g.Length));
    }

    private static bool IsMilletOrBuckwheat(TraitEntry entry) =>
        !entry.Key.Contains("nudel", StringComparison.Ordinal)
        && (entry.Key.StartsWith("hirse", StringComparison.Ordinal)
            || entry.Key.StartsWith("buchweizen", StringComparison.Ordinal)
            || entry.Key is "kasha" or "kascha");

    /// <summary>Whether the name goes on behind the grain with something that is no form, state or place of the grain itself.</summary>
    private static bool IsNamedOn(string text, int start)
    {
        var suspended = SuspendedGrain().Match(text, start);
        if (suspended.Success)
        {
            var whole = suspended.Groups["whole"];
            return !SuspendedForm().IsMatch(whole.Value) || IsNamedOn(text, whole.Index + whole.Length);
        }

        // Where the line writes nouns with a capital, a small word is none ("Hirse fertig gegart").
        var hasCapitals = text.Any(char.IsUpper);
        for (var next = NextWord().Match(text, start); next.Success; next = NextWord().Match(text, next.Index + next.Length))
        {
            var word = next.Groups["word"].Value;
            if (EndsTheName().IsMatch(word))
            {
                return false;
            }

            if (!FormOfTheGrain().IsMatch(word) && !PreparationWords.Describes(word) && !IsStateWithACapital(word)
                && !(hasCapitals && char.IsLower(word[0])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>"Hirse Gekocht", but not "Hirse Geschnetzeltes": with an ending and a capital the word is a noun.</summary>
    private static bool IsStateWithACapital(string word) =>
#pragma warning disable CA1308 // the preparation words are lower case by design
        PreparationWords.Split(word.ToLowerInvariant()).Food.Length == 0;
#pragma warning restore CA1308

    [GeneratedRegex(@"(?:hirse|buchweizen|kasc?ha)(?<tail>\p{L}*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GrainWord();

    [GeneratedRegex(@"\G(?:\s+|-)(?<word>\p{L}+\.?)", RegexOptions.CultureInvariant)]
    private static partial Regex NextWord();

    /// <summary>"Hirse- und Gemüse<b>bratlinge</b>": the grain shares the end of the last word.</summary>
    [GeneratedRegex("""
        \G-(?=[\s,/&+])(?:[\s,/&+]+(?:(?:und|oder|sowie|bzw\.?)\s+)?\p{L}+-(?=[\s,/&+]))*
        [\s,/&+]*(?:(?:und|oder|sowie|bzw\.?)\s+)?(?<whole>[\p{L}-]*)
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SuspendedGrain();

    [GeneratedRegex("(?:körnern?|flocken?|mehl|grie(?:ss|ß)|grütze|schrot|kleie|keime|keimlinge|sprossen)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SuspendedForm();

    [GeneratedRegex(
        "^(?:und|o|oder|menge|sowie|bzw|beziehungsweise|wahlweise|alternativ|ca|circa|etwa|evtl|ggf|mit|ohne|samt|plus|dazu|etwas|wenig|statt|für|zum|zur|als|aus|von|vom|im|in|an|am"
        + "|nach|gemä(?:ss|ß)|laut|wie|je|pro|z|unter|über|bei|auf|bis|inkl|inklusive|eine?[nmrs]?|zwei|drei|vier|fünf|sechs|halbe?[nrs]?)\\.?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EndsTheName();

    /// <summary>What the grain itself is sold as, and where it comes from.</summary>
    [GeneratedRegex("""
        (?:^|vollkorn)(?:korns?|körnern?|koernern?|kerne?n?|saat|grütze|gruetze|schrot|flocken?|mehl|grie(?:ss|ß)|kleie|keime|keimlinge|sprossen)$
        | ^(?:s|\p{L}*hirse|buchweizen|vollkorn|instant|express|parboiled|\p{L}+frei(?:e[nrs]?)?|bio|natur|demeter|qualität|rest|reste|packung|(?:koch)?beutel|kasc?ha|trocken|ganz\p{L}*|roh\p{L}*|pur|gar|mittel(?:fein|grob)?|(?:trocken|koch|abtropf)gewicht|hell\p{L}*|dunkel|braun\p{L}*)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex FormOfTheGrain();

    /// <summary>
    /// "Bratlinge aus Hirse", "Bratlinge Hirse", "Salat mit Linsen und Hirse", "Brot (Buchweizen)". A grain with an amount of its own
    /// ("Salat mit 50 g Hirse") is cooked for the dish and can be replaced.
    /// </summary>
    [GeneratedRegex("""
        (?:bratlinge?n?|br(?:ei|eie|ote?|ötchen|oetchen|ötli|oetli)|nudeln?|pasta|teigwaren|spaghetti|penne|spätzle|gnocchi|porridge|müe?sli|granola|riegel
        |pfannkuchen|kuchen|pancakes?|cr[eê]pes?|galettes?|blinis?|waffeln?|omelette?|burger|patt(?:y|ies)|buletten?|frikadellen?|laibchen|küchle|tätschli|plätzchen
        |bällchen|puffer|taler|nuggets|schnitzel|medaillons|falafel|knödel|klö(?:ss|ß)e|nocken|salate?|suppe|eintopf|auflauf|gratin|risotto|pfanne|bowl
        |k(?:ö|oe)fte|(?:hack)?braten|taboul[eé]h?|tabb?oul[eé]h?|cracker|knäcke|zwieback|fladen|tortillas?|wraps?|kekse?|guetzli|grissini|toast|baguette|pizza|pizzab(?:o|ö)den|quiche|strudel|chips|pudding|dessert|teig)
        (?:\s*\(|\s+(?:mit|aus|von|auf\s+basis)\b|\s(?=hirse|buchweizen|kasc?ha))[^\d;)]*?(?:hirse|buchweizen|kasc?ha)
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex MadeWithGrain();
}
