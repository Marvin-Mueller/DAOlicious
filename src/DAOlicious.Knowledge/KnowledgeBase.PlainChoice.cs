using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// When "A oder B" really leaves only one of the two in the dish. A swap on such a line is freed of what the other food
/// carries, so every doubt counts against it: a word nobody expects, a second food in one of the alternatives.
/// </summary>
public sealed partial class KnowledgeBase
{
    private const string AndOr = " und/oder ";

    /// <summary>
    /// The name with every "both, if you like" as "und/oder". The parser writes "Speck und / oder Schmand" as "speck oder
    /// schmand" and leaves out the remark of "Schmand oder Speck, gerne auch beides", so the line decides too.
    /// </summary>
    private static string WithAndOr(string canonicalName, string line)
    {
        var name = AndOrInName().Replace(canonicalName, AndOr);
        return AllowsBoth(line) ? PlainOr().Replace(name, AndOr) : name;
    }

    private static bool AllowsBoth(string line) => AndOrInLine().IsMatch(line) || BothWanted().IsMatch(line);

    /// <summary>Whether the line says nothing but the names of its alternatives, their amounts and how they are cut.</summary>
    private static bool SaysOnlyTheChoice(string canonicalName, string line)
    {
        var named = Words().Matches(canonicalName).Select(w => w.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return !line.AsSpan().ContainsAny('&', '+')
            && !AllowsBoth(line)
            && Words().Matches(line).Select(w => w.Value).All(w => named.Contains(w)
                || ChoiceOrAmount().IsMatch(w)
                || (PreparationWords.Describes(w) && !Together().IsMatch(w)));
    }

    /// <summary>
    /// "Nudeln auf Schmand" and "Nudelauflauf Schmand" name two foods whatever stands between them: two words that are a food
    /// each, or a cut with one on either side ("crème fraîche | auf nudeln"). The parser keeps some remarks in the name
    /// ("schmand gemischt", "zusätzlich schmand"), so beside the food only an adjective in front, a cut or an amount may stand.
    /// </summary>
    private bool NamesOneFood(string alternative)
    {
        string[] words = [.. Words().Matches(alternative).Select(w => w.Value)];
        var food = Array.FindIndex(words, Known);
        return words.Count(Known) < 2
            && !Array.Exists(words, w => Together().IsMatch(w))
            && (food < 0 || words.Index().All(w => w.Index == food
                || ChoiceOrAmount().IsMatch(w.Item)
                || PreparationWords.Describes(w.Item)
                || (w.Index < food && Attributive().IsMatch(w.Item))))
            && !Enumerable.Range(1, Math.Max(words.Length - 1, 0))
                .Any(cut => Known(string.Join(' ', words[..cut])) && Known(string.Join(' ', words[cut..])));
    }

    [GeneratedRegex(@"\p{L}+", RegexOptions.CultureInvariant)]
    private static partial Regex Words();

    /// <summary>What the parser leaves of "und/oder", "u./o." and "and/or": "und oder", "und oder o.", "u oder o", "and oder or".</summary>
    [GeneratedRegex(@"\s+(?:(?:und|oder|od\.?|and|or|[uo]\.?|&)(?![\p{L}.])[\s/]*){2,}(?<=[\s/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AndOrInName();

    [GeneratedRegex(@"(?<!(?<!\p{L})(?:mit|ohne))\s+oder\s+(?!(?:mit|ohne)(?!\p{L}))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlainOr();

    [GeneratedRegex("""
        \s*(?<!\p{L})(?:
            (?:und|and|u\.?|&|\+)\s*/\s*(?:oder|od\.?|or|o\.?)
          | (?:oder|od\.?|or|o\.?)\s*/\s*(?:und|and|u\.?|&|\+)
          | (?:und|and|&)\s+(?:oder|or) | (?:oder|or)\s+(?:und|and|&)
        )(?!\p{L})\s*
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex AndOrInLine();

    /// <summary>The remark that says it in other words: "gerne auch beides", "je zur Hälfte", "halb und halb".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:beide[mnrs]?|h(?:ä|ae)lften?|halb\s+(?:und|u\.|&)\s+halb|halbe\s*[-/]\s*halbe)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BothWanted();

    /// <summary>Not "Dose" and "Glas": the pack brings loads of its own.</summary>
    [GeneratedRegex("""
        ^(?:oder|od|bzw|beziehungsweise|respektive|resp|alternativ|ersatzweise|wahlweise|und|je|nach|wahl|belieben|geschmack|ca|circa|etwa|etwas
        |k?g|mg|gramm|[mcd]?l|liter|[et]l|esslöffel|teelöffel|msp|messerspitzen?|prisen?|tassen?|becher|st|stk|stücke?|stück|scheiben?|würfeln?|streifen
        |in|pck|pkg|packung(?:en)?|päckchen|bund|handvoll|bio)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex ChoiceOrAmount();

    /// <summary>"rote", "griechischer": told by the ending.</summary>
    [GeneratedRegex(@"\p{L}{2,}e[mnrs]?$", RegexOptions.CultureInvariant)]
    private static partial Regex Attributive();

    /// <summary>Words of the cook that put both foods in the bowl: "gemischt", "vermengt", "zusammen", "zusätzlich", "darauf".</summary>
    [GeneratedRegex("misch|meng|mix|zusätz|kombini|rühr|zusammen|miteinander|gemeinsam|halb|abwechselnd|^dar|^durch$|^wieder$|^extra$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Together();
}
