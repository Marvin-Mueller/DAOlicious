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
/// Bedarf" and "Mehl, glutenfrei, nach Bedarf", which are about the amount; and an alternative
/// ("oder evtl. glutenfreies Mehl"), which is rated on its own (<see cref="WithoutOffer"/>).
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
        + @"|für\s+(?:veganer|vegetarier|allergiker)(?:innen)?)";

    /// <summary>"glutenfrei, auch vegan" and "und auch vegan" add a second certain word instead of offering one.</summary>
    private const string AlsoOffered = @"(?=auch)(?<!(?<!\p{L})(?:und|als|sowie)\s{1,3}|" + FreeWord + @"\s{0,3},\s{0,3})auch";

    private const string InFront = "(?<leavesOut>" + LeavesOut + ")|" + OnRequest + "|gerne?|" + AlsoOffered;

    private const string Behind =
        "(?:" + LeavesOut + "|" + OnRequest + "|(?:auch\\s+)?(?:möglich|moeglich)|geht\\s+auch|nicht\\s+(?:zwingend\\s+)?" + Need + ")";

    /// <summary>What may stand between "bei Bedarf" and the word: "bei Bedarf <b>durch eine</b> vegane".</summary>
    private const string Filler =
        @"(?:(?:auch|gerne?|lieber|einfach|unbedingt|zwingend|rein|eine?[mnrs]?|d(?:ie|as|er|en|em)|zu|zur|in|durch|gegen|mit|als|auf)\s+){0,5}";

    private const string FreeWord =
        @"(?<!\p{L})(?:\p{L}+-?frei|vegan|vegetarisch|pflanzlich|ungeschwefelt|veggie)(?:e[mnrs]?)?(?!\p{L})-?";

    /// <summary>"laktose- und glutenfrei", "glutenfrei/vegan": what is offered together. The bounds keep long lines cheap.</summary>
    private const string FreeWords =
        "(?<free>" + SharedFree + FreeWord + "(?:" + Joiner + Filler + SharedFree + FreeWord + "){0,5})";

    private const string SharedFree = @"(?:(?<!\p{L})\p{L}+-" + Joiner + "){0,5}";

    private const string Joiner = @"\s*(?:,|" + CloseJoiner + @")\s*";

    private const string CloseJoiner = @"(?:/|&|\+|(?:und|oder|sowie|bzw\.?)(?!\p{L}))";

    /// <summary>What a "nicht" covers: "nicht vegan, glutenfrei" is gluten-free, so it ends at a comma.</summary>
    private const string NegatedWords = @"(?:(?<!\p{L})\p{L}+-\s*" + CloseJoiner + @"\s*){0,5}" + FreeWord
        + @"(?:\s*" + CloseJoiner + @"\s*" + Filler + @"(?:(?<!\p{L})\p{L}+-\s*" + CloseJoiner + @"\s*){0,5}" + FreeWord + "){0,5}";

    private const string Without = @"ohne(?!\p{L})[^,;()]*?(?=(?<!\p{L})mit(?!\p{L})|[,;()]|\z)";

    /// <summary>The "und" of "vegane und evtl. glutenfreie Kekse", which joins nothing once the offer is gone.</summary>
    private const string JoinedToFree = "(?:(?<=" + FreeWord + @")\s*(?:,|/|&|\+|(?:und|sowie)(?!\p{L}))\s*)?";

    private const string OfferGap = @")\.?(?:\s*\)\s*|[\s:,(–-]+)" + Filler;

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
        var rest = Tidy(OneOfferRegex().Replace(name, m => offered.Contains(StemOf(m.Groups["word"].Value)) ? " " : m.Value));
        return (rest.Length > 0 ? rest : name, line);
    }

    /// <summary>
    /// An alternative of an either-or line without the word that offers it: in "Mehl oder ggf.
    /// glutenfreies Mehl" the cook who takes the second one takes gluten-free flour.
    /// </summary>
    public static string WithoutOffer(string alternative) => LeadingOfferRegex().Replace(alternative, string.Empty);

    private static string DropFrom(string text)
    {
        var meant = NegatedRegex().Replace(text, " ");
        var certain = InFrontRegex().Replace(meant, m => IsClear(m, meant) ? m.Value : " ");
        var rest = BehindRegex().Replace(certain, m => IsAmount(m, certain) ? m.Value : " ");
        var tidy = rest == text ? text : Tidy(rest);
        return tidy.Length > 0 ? tidy : text;
    }

    /// <summary>True where the word belongs to a food that may be left out, or to an alternative.</summary>
    private static bool IsClear(Match offer, string text)
    {
        // Only the last few letters, so that a long line with many offers stays cheap.
        var wordInFront = text[Math.Max(0, offer.Index - 24)..offer.Index];
        return AlternativeRegex().IsMatch(wordInFront)
            || (offer.Groups["leavesOut"].Success
                && !text.Take(offer.Index).Any(char.IsLetterOrDigit)
                && NamesFoodRegex().IsMatch(text, offer.Groups["free"].Index + offer.Groups["free"].Length));
    }

    /// <summary>"Mehl, glutenfrei, nach Bedarf": behind a comma of its own, outside a note in brackets, it says how much.</summary>
    private static bool IsAmount(Match offer, string text)
    {
        var before = text.AsSpan(0, offer.Groups["amount"].Index);
        return offer.Groups["amount"].Success && before.LastIndexOf('(') <= before.LastIndexOf(')');
    }

    private static IEnumerable<string> FreeStems(string text) => FreeWordRegex().Matches(text).Select(m => StemOf(m.Value));

    private static string StemOf(string freeWord) => EndingRegex().Replace(TraitMatcher.Fold(freeWord), string.Empty);

    private static string Tidy(string text) => SpacesRegex().Replace(text, " ").Trim();

    [GeneratedRegex(JoinedToFree + @"(?<!\p{L})(?:" + InFront + OfferGap + "(?:" + Without + "|" + FreeWords + ")", Options)]
    private static partial Regex InFrontRegex();

    [GeneratedRegex(JoinedToFree + @"(?<!\p{L})(?:nicht|keine?[mnrs]?" + OfferGap + "(?:" + Without + "|" + NegatedWords + ")", Options)]
    private static partial Regex NegatedRegex();

    [GeneratedRegex(@"\A(?:" + InFront + OfferGap + "(?=" + SharedFree + FreeWord + ")", Options)]
    private static partial Regex LeadingOfferRegex();

    /// <summary>Only up to the end of the note: "Nudeln (glutenfrei), bei Bedarf mehr" are gluten-free.</summary>
    [GeneratedRegex(FreeWords + @"(?:(?<amount>\s*,\s*(?=nach\s+(?:bedarf|belieben)))|[\s:,(–-]+)" + Behind + @"(?!\p{L})\.?(?=\s*(?:[,;.:)]|\z|(?:verwenden|nehmen|benutzen|kaufen)(?!\p{L})))", Options)]
    private static partial Regex BehindRegex();

    [GeneratedRegex(FreeWord, Options)]
    private static partial Regex FreeWordRegex();

    /// <summary>One free-from word with its shared first parts ("laktose- und glutenfreies") and what joined it to the others.</summary>
    [GeneratedRegex("(?:(?<=" + FreeWord + ")" + Joiner + ")?" + SharedFree + "(?<word>" + FreeWord + ")(?:" + Joiner + "(?=" + SharedFree + FreeWord + "))?", Options)]
    private static partial Regex OneOfferRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:oder|alternativ|ersatzweise|bzw\.?)[\s:]*\z", Options)]
    private static partial Regex AlternativeRegex();

    /// <summary>The food behind "vegane" or "laktose- und glutenfreie"; the bare "vegan" names none.</summary>
    [GeneratedRegex(@"\G(?:(?<=e[mnrs]?)\s+|(?<=-))\p{L}", Options)]
    private static partial Regex NamesFoodRegex();

    [GeneratedRegex(@"(?<=(?:frei|vegan|isch|lich|felt))e[mnrs]?\z", RegexOptions.CultureInvariant)]
    private static partial Regex EndingRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
