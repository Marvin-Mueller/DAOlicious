using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What both words of a choice promise: "vegetarisches Hack (wahlweise vegan)" is never meat, whichever
/// the cook takes, so the weaker word stays and only the stronger one goes.
/// </summary>
internal static partial class OfferedFreeWords
{
    /// <summary>
    /// The words a stronger one includes. "vegan oder evtl. laktosefrei" is left out on purpose: the
    /// lactose-free pick is made of milk, so the plain food is rated and its swaps are offered.
    /// </summary>
    private static readonly Dictionary<string, string[]> Includes = new(StringComparer.Ordinal)
    {
        ["vegan"] = ["pflanzlich", "vegetarisch", "eifrei"],
        ["pflanzlich"] = ["vegetarisch", "eifrei"],
    };

    private static readonly Dictionary<string, string> SameWord = new(StringComparer.Ordinal)
    {
        ["veggie"] = "vegetarisch",
        ["lactosefrei"] = "laktosefrei",
        ["fructosefrei"] = "fruktosefrei",
    };

    /// <summary>Behind foods that are named together a kept word would free all of them, so nothing is kept there.</summary>
    private static List<string> SharedBy(Match choice, string text)
    {
        if (choice.Groups["not"].Success || !IsAboutOneFood(choice, text))
        {
            return [];
        }

        var (first, second) = (choice.Groups["words"].Value, choice.Groups["free"].Value);
        var (firstStems, secondStems) = (PromisesIn(first), PromisesIn(second));
        var firstIsList = first.Contains(',', StringComparison.Ordinal) && !choice.Groups["bare"].Success;
        var shared = firstStems.Concat(secondStems).Distinct(StringComparer.Ordinal)
            .Where(s => Promise(firstStems, s, firstIsList || EitherRegex().IsMatch(first))
                && Promise(secondStems, s, second.Contains(',', StringComparison.Ordinal) || EitherRegex().IsMatch(second)))
            .ToList();
        return [.. shared.Where(s => !shared.Exists(other => other != s && IsIncludedIn(other, s)))];
    }

    /// <summary>
    /// "Hack (vegetarisch oder evtl. vegan), gehackt" but not "... und 100 g Speck". A word that is not known to
    /// only describe the food counts as another one, because missing that would hide its load. In front of
    /// its noun the word belongs to that noun, unless both are a note on the food before ("Speck (vegetarisches ...").
    /// </summary>
    private static bool IsAboutOneFood(Match choice, string text)
    {
        var before = text.AsSpan(0, choice.Index);
        var behind = text.AsSpan(choice.Index + choice.Length);
        return choice.Groups["food"].Length > 0 || NounBehindRegex().IsMatch(text, choice.Index + choice.Length)
            ? !IsInANote(choice, text)
            : OneFoodRegex().IsMatch(before) && OnlyDescribesRegex().IsMatch(behind);
    }

    /// <summary>"Schinken (vegetarische Würstchen, wahlweise vegan)": a word in the note must not free the food in front of it.</summary>
    private static bool IsInANote(Match choice, string text) =>
        !IsOutsideBrackets(choice.Index, text) && !OnlyDescribesRegex().IsMatch(text.AsSpan(0, choice.Index));

    /// <summary>"vegan und glutenfrei" promises both, "vegan/glutenfrei" only what each of them does.</summary>
    private static bool Promise(List<string> stems, string word, bool eitherOf) =>
        eitherOf ? stems.TrueForAll(s => IsIncludedIn(s, word)) : stems.Exists(s => IsIncludedIn(s, word));

    private static bool IsIncludedIn(string stronger, string word) =>
        stronger == word || (Includes.TryGetValue(stronger, out var included) && included.Contains(word));

    private static List<string> PromisesIn(string words) => [.. FreeStems(words).Select(s => SameWord.GetValueOrDefault(s, s))];

    /// <summary>An offer in front of the first word stays, so it is judged like any other: "Hack (evtl. vegetarisch oder ggf. vegan)" is meat.</summary>
    private static string BeforeTheWords(Match choice) =>
        choice.Groups["first"].Value[..(choice.Groups["words"].Index - choice.Groups["first"].Index)];

    /// <summary>As the first word is written, so "Veggie Hack" keeps its name and "veganes Hack" becomes "vegetarisches Hack".</summary>
    private static string Written(List<string> shared, Match choice)
    {
        var first = FreeWordRegex().Matches(choice.Groups["words"].Value).Select(m => m.Value).ToList();
        return string.Join(" und ", shared.Select(s =>
            first.Find(w => PromisesIn(w).Contains(s)) ?? (s + EndingOf(first[^1]))));
    }

    /// <summary>
    /// The words a choice in this line weakens, with the word that stays. Only where the line says the word
    /// once: a second "vegan" may belong to another food.
    /// </summary>
    private static Dictionary<string, string> WeakerIn(string rawText)
    {
        var said = FreeStems(rawText).ToList();
        var weaker = new Dictionary<string, string>(StringComparer.Ordinal);
        var line = SharedFirstPartRegex().Replace(rawText, WithItsOwnEnd);
        foreach (Match choice in OfferedChoiceRegex().Matches(line))
        {
            foreach (var word in FreeStems(choice.Value).Where(w => said.Count(s => s == w) == 1))
            {
                if (SharedBy(choice, line).Find(s => s != word && IsIncludedIn(SameWord.GetValueOrDefault(word, word), s)) is { } kept)
                {
                    weaker[word] = kept;
                }
            }
        }

        return weaker;
    }

    private const string Joining = @"(?:und|oder|sowie|bzw|mit|plus|samt|nebst|inkl|inklusive|in|im|auf|zu|zum|zur|für|aus|von|ohne|statt|alternativ|ersatzweise|wahlweise)(?!\p{L})";

    private const string Unit = @"(?:kg|g|ml|cl|dl|l|cm|mm|el|tl|stück|stk|stücke|scheiben?|pck|pkg|packung(?:en)?|päckchen|pakete?|becher|dosen?|b(?:ü|ue)chsen?|gläser|glas|flaschen?|portion(?:en)?)(?!\p{L})\.?";

    /// <summary>Amounts, packs, states and what is done with the food: nothing that could be a food of its own.</summary>
    private const string Describing = @"(?>(?:[^\p{L}\d]|\d[\d.,/–-]*|(?<!\p{L})(?:" + Unit
        + "|(?:ca|circa|etwa|menge|à|je|sehr|optional|zimmerwarm|raumtemperatur|küchenfertig"
        + "|(?:fein|grob|klein|dünn|dick)?(?:gehackt|gewürfelt|geschnitten|gerieben|geraspelt|gemahlen|zerkleinert)"
        + @"|(?:an|vor|ab|auf)?(?:gebraten|gegart|gekocht|getropft|getaut|gewärmt|geschlagen)|zerbröselt|zerkrümelt|tiefgekühlt|tk|gekühlt|frisch|fein|grob|klein|kalt|warm|lauwarm)(?:e[mnrs]?)?(?!\p{L})"
        + @"|(?:zum|zur|fürs?|für\s+(?:die|den|das))\s+(?:an|be|ver)?(?:braten|servieren|garnieren|bestreuen|bestreichen|binden|verfeinern|kochen|backen|füllen|füllung|sauce|soße|teig)(?!\p{L})"
        + @"|nach\s+(?:geschmack|belieben|bedarf|wahl)(?!\p{L})|(?:aus|von|vom)\s+(?:(?:dem|der)\s+)?(?:kühlregal|dose|b(?:ü|ue)chse|glas|packung)(?!\p{L})))*)";

    /// <summary>A list, not the ending: in small letters "butter milch" and "käse hack" look the same and are two foods.</summary>
    private const string SmallWord = "(?:frisch|roh|fein|grob|mager|fett|gemischt|gehackt|gewürfelt|gerieben|gekocht|gebraten|geräuchert|getrocknet|tiefgekühlt|gekühlt|weich|fest|hart|kalt|warm|klein|groß|dünn|dick|gut|hell|dunkel|weiß|schwarz|rot|grün|gelb|braun|jung|reif|mild|würzig|scharf|süß|ungesüßt|gesalzen|ungesalzen|natur|einfach|normal|fertig|selbstgemacht|hausgemacht|regional)e";

    private static bool IsOneFood(string pick) => OnePickRegex().IsMatch(pick);

    private static string EndingOf(string freeWord) => EndingRegex().Match(freeWord).Value;

    [GeneratedRegex(@"/|(?<!\p{L})(?:oder|bzw)(?!\p{L})", Options)]
    private static partial Regex EitherRegex();

    [GeneratedRegex(@"\G(?<=e[mnrs]?)\s+(?!" + Joining + @")\p{L}", Options)]
    private static partial Regex NounBehindRegex();

    /// <summary>One noun, with only small words, a pack or an amount in front of it: "2 Pck. frisches Hack (".</summary>
    [GeneratedRegex(@"\A[^\p{L}]*(?:(?!" + Joining + @")(?:" + Unit + @"|bio|" + SmallWord + @"[mnrs]?)\s{1,3}){0,5}(?!" + Joining + @")\p{L}[\p{L}-]{0,60}" + Describing + @"\z", Options)]
    private static partial Regex OneFoodRegex();

    /// <summary>
    /// The rest of a pick that is a single food: nothing, or one noun and what only describes it. An allow list, because every
    /// other word or sign may add a food. So may a hyphen ("Reis-Käse").
    /// </summary>
    [GeneratedRegex(@"\A[^\p{L}]*(?:(?!" + Joining + @")(?:" + Unit + @"|bio|" + SmallWord + @"[mnrs]?)\s{1,3}){0,5}(?:(?!" + Joining + @")\p{L}{1,60}(?!-\p{L}))?" + Describing + @"\z", Options)]
    private static partial Regex OnePickRegex();

    [GeneratedRegex(@"\A" + Describing + @"\z", Options)]
    private static partial Regex OnlyDescribesRegex();
}
