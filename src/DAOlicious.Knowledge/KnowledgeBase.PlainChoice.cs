using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// When "A oder B" really leaves only one of the two in the dish. A swap on such a line is freed of what the other food
/// carries, so every doubt counts against it: a word nobody expects, a second food in one of the alternatives.
/// </summary>
public sealed partial class KnowledgeBase
{
    private const string AndOr = " und/oder ";

    private const string AndOrMark = "\n";

    /// <summary>
    /// The name with every "both, if you like" as "und/oder". The parser writes "Speck und / oder Schmand" as "speck oder
    /// schmand" and leaves out the remark of "Schmand oder Speck, gerne auch beides", so the line decides too.
    /// </summary>
    private static string WithAndOr(string canonicalName, string line)
    {
        var name = AndOrInName().Replace(canonicalName, AndOr);
        return BothWanted().IsMatch(line) || JoinsAlternatives(name, line) ? PlainOr().Replace(name, AndOr) : name;
    }

    /// <summary>
    /// Whether an "und/oder" of the line stands between two of its foods. The one of "Butter oder Öl für die Pfanne und/oder
    /// Form" is about something else and leaves the choice as it is.
    /// </summary>
    private static bool JoinsAlternatives(string name, string line)
    {
        string[][] alternatives = [.. PlainOr().Split(name).Select(WordsOf)];
        return PlainOr().Split(AndOrInLine().Replace(line, AndOrMark))
            .Select(part => part.Split(AndOrMark))
            .Any(sides => Enumerable.Range(1, sides.Length - 1).Any(cut => JoinsTwo(WordsOf(sides[cut - 1]), WordsOf(sides[cut]))));

        bool JoinsTwo(string[] before, string[] behind)
        {
            return alternatives.Index().Any(a => IsNamedIn(before, a.Item)
                && alternatives.Index().Any(b => b.Index != a.Index && IsNamedIn(behind, b.Item)));
        }
    }

    /// <summary>The line may hold only a part of the word: "Hasel- und/oder Walnüsse" is "haselnüsse oder walnüsse".</summary>
    private static bool IsNamedIn(string[] words, string[] alternative) => words.Any(w => alternative.Any(a =>
        a.Equals(w, StringComparison.OrdinalIgnoreCase)
        || (w.Length > 2 && (a.StartsWith(w, StringComparison.OrdinalIgnoreCase) || a.EndsWith(w, StringComparison.OrdinalIgnoreCase)))));

    private static string[] WordsOf(string text) => [.. Words().Matches(text).Select(w => w.Value)];

    private static bool AllowsBoth(string line) => AndOrInLine().IsMatch(line) || BothWanted().IsMatch(line);

    /// <summary>Whether the line says nothing but the names of its alternatives, their amounts and how they are cut.</summary>
    private static bool SaysOnlyTheChoice(string canonicalName, string line)
    {
        var named = WordsOf(canonicalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return !line.AsSpan().ContainsAny('&', '+')
            && !AllowsBoth(line)
            && !PartsOfEach().IsMatch(line)
            && WordsOf(line).All(w => named.Contains(w) || SaysHow(w));
    }

    /// <summary>
    /// "Nudeln auf Schmand" and "Nudelauflauf Schmand" name two foods whatever stands between them: two words that are a food
    /// each, or a cut with one on either side ("crème fraîche | auf nudeln"). The parser keeps some remarks in the name
    /// ("schmand gemischt", "zusätzlich schmand"), so beside the food only an adjective in front, a cut or an amount may stand.
    /// </summary>
    private bool NamesOneFood(string alternative)
    {
        var words = WordsOf(alternative);
        // The shortest run of words that is a food: "schmand", but "crème fraîche" as a whole.
        var (start, end) = Enumerable.Range(1, words.Length)
            .SelectMany(length => Enumerable.Range(0, words.Length - length + 1).Select(from => (Start: from, End: from + length)))
            .FirstOrDefault(run => Known(string.Join(' ', words[run.Start..run.End])));
        return end > 0
            && words[..start].All(w => SaysHow(w) || Attributive().IsMatch(w))
            && words[end..].All(SaysHow)
            && !Enumerable.Range(1, words.Length - 1)
                .Any(cut => Known(string.Join(' ', words[..cut])) && Known(string.Join(' ', words[cut..])));
    }

    private static bool SaysHow(string word) =>
        ChoiceOrAmount().IsMatch(word) || (PreparationWords.Describes(word) && !Together().IsMatch(word));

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

    /// <summary>
    /// The remark that says it in other words: "gerne auch beides", "je zur Hälfte", "halb und halb". Not "für beide Seiten" and
    /// "die Hälfte zum Bestreichen", which say nothing about the choice.
    /// </summary>
    [GeneratedRegex("""
        (?<!\p{L})(?:
            beide[ms] | (?:oder|auch|gerne?|alle)\s+beide
          | (?:je|jeweils)\s+(?:zur|die|eine)\s+h(?:ä|ae)lfte | h(?:ä|ae)lfte\s*(?:[-/]|und|u\.|&)\s*h(?:ä|ae)lfte
          | halbe?\s*(?:[-/]|und|u\.|&)\s*halbe?
        )(?!\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex BothWanted();

    /// <summary>
    /// A share of each may mean both: "50:50", "50/50", "50 %", "je 50 g", "beide", "die Hälfte". Not "1/2", which is an amount,
    /// and not "je nach Geschmack".
    /// </summary>
    [GeneratedRegex("""
        \d\s*:\s*\d | (?<!\d)(\d+)\s*[-–/]\s*\1(?!\d) | \d{2}\s*/\s*\d{2} | %
        | (?<!\p{L})(?:je(?!\s+nach(?!\p{L}))|beide[nr]?|h(?:ä|ae)lften?)(?!\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PartsOfEach();

    /// <summary>Not "Dose" and "Glas": the pack brings loads of its own.</summary>
    [GeneratedRegex("""
        ^(?:oder|od|bzw|beziehungsweise|respektive|resp|alternativ|ersatzweise|wahlweise|und|je|nach|wahl|belieben|geschmack|ca|circa|etwa|etwas
        |k?g|mg|gramm|[mcd]?l|liter|[et]l|esslöffel|teelöffel|msp|messerspitzen?|prisen?|tassen?|becher|st|stk|stücke?|stück|scheiben?|würfeln?|streifen
        |in|pck|pkg|packung(?:en)?|päckchen|bund|handvoll|bio)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex ChoiceOrAmount();

    /// <summary>"rote", "griechischer": told by the ending. Not "-em" and "-en" ("ausserdem", "daneben").</summary>
    [GeneratedRegex(@"^(?!später|weiter|immer|(?:über|unter|hinter|au(?:ß|ss)er|ohne|sowie|(?:in|ex)klusive)$)\p{L}{2,}e[rs]?$", RegexOptions.CultureInvariant)]
    private static partial Regex Attributive();

    /// <summary>Words of the cook that put both foods in the bowl: "gemischt", "vermengt", "zusammen", "zusätzlich", "darauf".</summary>
    [GeneratedRegex("misch|meng|mix|zusätz|kombini|rühr|zusammen|miteinander|gemeinsam|halb|abwechselnd|^dar|^durch$|^wieder$|^extra$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Together();
}
