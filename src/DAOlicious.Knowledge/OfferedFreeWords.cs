using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "200 g Mehl, <b>bei Bedarf glutenfrei</b>": the recipe only offers the gluten-free kind, or even says
/// it is not meant ("nicht glutenfrei"), so the food as written still holds its gluten. Such a word
/// leaves the line before anything is rated and frees nothing; the plain food and its swaps remain.
///
/// In doubt the word counts as offered, because the other reading would hide an allergen. Three
/// wordings are clear enough to stay: "evtl. vegane Butter" at the start of a line, where the
/// butter may be left out and not the "vegan" (as in structural_role.py); "glutenfreies Mehl nach
/// Bedarf", which is about the amount; and an alternative ("oder evtl. glutenfreies Mehl"), which
/// is rated on its own.
/// </summary>
internal static partial class OfferedFreeWords
{
    /// <summary>These may leave out the whole food when they start the line.</summary>
    private const string LeavesOut = @"(?:evtl|evt|eventuell|optional|n\.\s*b|nach\s+belieben|wer\s+(?:mag|will|möchte))";

    private const string Need =
        "(?:nötig|noetig|notwendig|erforderlich|gewünscht|gewuenscht|erwünscht|erwuenscht|gewollt|benötigt|benoetigt|möglich|moeglich|vorhanden|verfügbar|verfuegbar)";

    private const string OnRequest =
        @"(?:(?:bei|nach|auf|je\s+nach)\s+(?:bedarf|wunsch)|(?:falls|wenn|sofern)\s+(?:\p{L}+\s+)?" + Need
        + @"|ggfs?|gegebenenfalls|wahlweise|(?:bei|je\s+nach)\s+(?:\p{L}+-?)?(?:unverträglichkeit|unvertraeglichkeit|verträglichkeit|vertraeglichkeit|intoleranz|allergie|sensitivität|zöliakie|zoeliakie)(?:en)?"
        + @"|für\s+(?:veganer|vegetarier)(?:innen)?)";

    private const string InFront =
        "(?<leavesOut>" + LeavesOut + ")|" + OnRequest + @"|(?<!(?<!\p{L})(?:und|als|sowie)\s+)auch|nicht|keine?[mnrs]?";

    private const string Behind =
        "(?:" + LeavesOut + "|" + OnRequest + "|(?:auch\\s+)?(?:möglich|moeglich)|geht\\s+auch|nicht\\s+(?:zwingend\\s+)?" + Need + ")";

    /// <summary>What may stand between "bei Bedarf" and the word: "bei Bedarf <b>durch eine</b> vegane".</summary>
    private const string Filler =
        @"(?:(?:auch|gerne?|lieber|einfach|unbedingt|zwingend|rein|eine?[mnrs]?|d(?:ie|as|er|en|em)|zu|zur|in|durch|gegen|mit|als|auf)\s+)*";

    private const string FreeWord =
        @"(?<!\p{L})(?:\p{L}+-?frei|vegan|vegetarisch|pflanzlich|ungeschwefelt|veggie)(?:e[mnrs]?)?(?!\p{L})-?";

    /// <summary>"laktose- und glutenfrei", "glutenfrei/vegan": what is offered together. The bounds keep long lines cheap.</summary>
    private const string FreeWords =
        "(?<free>" + SharedFree + FreeWord + "(?:" + Joiner + Filler + SharedFree + FreeWord + "){0,5})";

    private const string SharedFree = @"(?:(?<!\p{L})\p{L}+-" + Joiner + "){0,5}";

    private const string Joiner = @"\s*(?:,|/|&|\+|(?:und|oder|sowie|bzw\.?)(?!\p{L}))\s*";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>The name and the line without the words that are only offered.</summary>
    public static (string Name, string Line) Drop(string canonicalName, string rawText)
    {
        var line = DropFrom(rawText);
        var name = DropFrom(canonicalName);
        if (line == rawText)
        {
            return (name, line);
        }

        // The parser drops the "evtl." of "200 g evtl. glutenfreies Mehl" from the name, so the name also
        // loses a word that the line only offers and says nowhere else.
        var certain = FreeStems(line);
        var offered = FreeStems(rawText).Except(certain).ToHashSet(StringComparer.Ordinal);
        var rest = Tidy(FreeWordRegex().Replace(name, m => offered.Contains(StemOf(m.Value)) ? " " : m.Value));
        return (rest.Length > 0 ? rest : name, line);
    }

    private static string DropFrom(string text)
    {
        var rest = BehindRegex().Replace(InFrontRegex().Replace(text, m => IsClear(m, text) ? m.Value : " "), " ");
        var tidy = rest == text ? text : Tidy(rest);
        return tidy.Length > 0 ? tidy : text;
    }

    /// <summary>True where the word belongs to a food that may be left out, or to an alternative.</summary>
    private static bool IsClear(Match offer, string text)
    {
        var before = text[..offer.Index];
        return AlternativeRegex().IsMatch(before)
            || (offer.Groups["leavesOut"].Success
                && !before.Any(char.IsLetterOrDigit)
                && NamesFoodRegex().IsMatch(text, offer.Groups["free"].Index));
    }

    private static IEnumerable<string> FreeStems(string text) => FreeWordRegex().Matches(text).Select(m => StemOf(m.Value));

    private static string StemOf(string freeWord) => EndingRegex().Replace(TraitMatcher.Fold(freeWord), string.Empty);

    private static string Tidy(string text) => SpacesRegex().Replace(text, " ").Trim();

    [GeneratedRegex(@"(?<!\p{L})(?:" + InFront + @")\.?(?:\s*\)\s*|[\s:,(–-]+)" + Filler + "(?:ohne(?!\\p{L})[^,;()]*?(?=(?<!\\p{L})mit(?!\\p{L})|[,;()]|\\z)|" + FreeWords + ")", Options)]
    private static partial Regex InFrontRegex();

    /// <summary>Only up to the end of the note: "Nudeln (glutenfrei), bei Bedarf mehr" are gluten-free.</summary>
    [GeneratedRegex(FreeWords + @"[\s:,(–-]+" + Behind + @"(?!\p{L})\.?(?=\s*(?:[,;.:)]|\z|(?:verwenden|nehmen|benutzen|kaufen)(?!\p{L})))", Options)]
    private static partial Regex BehindRegex();

    [GeneratedRegex(FreeWord, Options)]
    private static partial Regex FreeWordRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:oder|alternativ|ersatzweise|bzw\.?)[\s:]*\z", Options)]
    private static partial Regex AlternativeRegex();

    /// <summary>"vegane Butter", not the bare "vegan".</summary>
    [GeneratedRegex(@"\G(?:\p{L}+e[mnrs]?\s+|\p{L}+-)\p{L}", Options)]
    private static partial Regex NamesFoodRegex();

    [GeneratedRegex(@"(?<=(?:frei|vegan|isch|lich|felt))e[mnrs]?\z", RegexOptions.CultureInvariant)]
    private static partial Regex EndingRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
