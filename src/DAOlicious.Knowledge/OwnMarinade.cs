using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "500 g Pouletbrust, mariniert" is a bought product, unless a step of the recipe marinates it: then
/// everything in the marinade is a line of its own. A wrong yes hides an allergen, so only a clause counts
/// that reads as a whole: this food first, then nothing but with what, in what and how long, then "marinieren".
/// The known phrases are replaced by signs first; any word left over leaves the line as bought, and so does a
/// seasoning that no other line names and any other line that may be meat or fish, too.
/// </summary>
public static partial class OwnMarinade
{
    private const int ShortestStem = 4;

    /// <summary>The line's text, with a note behind it when a step of the recipe makes its marinade.</summary>
    /// <param name="canonicalName">The food.</param>
    /// <param name="rawText">The recipe line.</param>
    /// <param name="steps">The recipe's instructions.</param>
    /// <param name="otherFoods">The foods of the recipe's other lines.</param>
    /// <param name="isMeatOrFish">Whether a food is, holds or may hold meat, fish or seafood; null when nothing is known about it.</param>
    public static string Note(
        string canonicalName, string rawText, IReadOnlyList<string>? steps, IReadOnlyList<string> otherFoods, Func<string, bool?> isMeatOrFish)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(rawText);
        ArgumentNullException.ThrowIfNull(otherFoods);
        ArgumentNullException.ThrowIfNull(isMeatOrFish);
        if (steps is not { Count: > 0 }
            || !TraitMatcher.IsMarinated($"{canonicalName} {rawText}")
            || SeveralFoods().IsMatch(canonicalName)
            || otherFoods.Any(f => MayBeMarinatedToo(f, isMeatOrFish)))
        {
            return rawText;
        }

        List<string> lines = [.. otherFoods.Select(Joined)];
        var text = string.Join('\n', steps);
        if (BoughtMarinade().Matches(text).Any(m => !IsLine(m.Value, lines)))
        {
            return rawText;
        }

        var ownWords = WordsOf(canonicalName);
        return Sentences(text).SelectMany(s => FoodsMarinatedIn(s, lines)).Any(IsThisLine)
            ? WithNote(rawText)
            : rawText;

        bool IsThisLine(string word)
        {
            return word is "fleisch" or "fisch"
                ? isMeatOrFish(canonicalName) == true
                : ownWords.Exists(own => IsSameFood(own, word))
                    && (PlantProtein().IsMatch(word) || isMeatOrFish(word) == true)
                    && !otherFoods.SelectMany(WordsOf).Any(other => MayMean(word, other));
        }
    }

    /// <summary>The same for a line whose marinade is made of other lines whatever the steps say, as on a label.</summary>
    public static string WithNote(string canonicalName, string rawText) =>
        TraitMatcher.IsMarinated($"{canonicalName} {rawText}") ? WithNote(rawText) : rawText;

    private static string WithNote(string rawText) => $"{rawText} ({TraitMatcher.OwnMarinadeNote})";

    private static List<string> WordsOf(string food) =>
        [.. TraitMatcher.Fold(food).Split(' ').Where(w => w.Length >= ShortestStem && !TraitMatcher.IsMarinated(w))];

    /// <summary>
    /// "Poulet" and "Pouletbruststreifen" are both the "Pouletbrust" of the line, while "Pouletgewürz" and
    /// "Lachskaviar" are foods of their own.
    /// </summary>
    private static bool IsSameFood(string a, string b)
    {
        var (longer, shorter) = a.Length >= b.Length ? (a, b) : (b, a);
        return longer.StartsWith(shorter, StringComparison.Ordinal) && CutOfMeat().IsMatch(longer[shorter.Length..]);
    }

    /// <summary>
    /// Whether a step may marinate this other line instead: a yes is the safe answer, so a food nobody knows
    /// ("4 Medaillons") counts, and which animal it is does not matter ("die Steaks" may be any of them).
    /// </summary>
    private static bool MayBeMarinatedToo(string food, Func<string, bool?> isMeatOrFish)
    {
        var words = TraitMatcher.Fold(food).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var foods = Array.FindAll(words, w => !IsSeasoning(w));
        if (foods.Length == words.Length)
        {
            return isMeatOrFish(food) ?? true;
        }

        // "Rindfleisch in Sauce" is meat, "helle Sojasauce" is none although nobody knows a "helle".
        return foods.Length > 0 && (isMeatOrFish(string.Join(' ', foods)) ?? BesideSeasoning().IsMatch(food));
    }

    /// <summary>
    /// Wider than <see cref="IsSameFood"/>, because here a yes is the safe answer: the "Steaks" may be the
    /// "Sojasteaks", the "Pouletfleisch" the "vegane Pouletstreifen".
    /// </summary>
    private static bool MayMean(string word, string other) =>
        !IsSeasoning(other)
        && (word.Contains(other, StringComparison.Ordinal)
            || other.Contains(word, StringComparison.Ordinal)
            || word.AsSpan().CommonPrefixLength(other) >= ShortestStem);

    internal static bool IsSeasoning(string word) => Seasoning().IsMatch(word);

    /// <summary>
    /// Whether another line names a seasoning of the marinade. A "Grillmarinade" must be named itself, the
    /// "Zitronensaft" may be the line "Zitrone".
    /// </summary>
    private static bool IsLine(string noun, List<string> lines)
    {
        var word = Joined(noun);
        return Generic().IsMatch(word)
            || lines.Exists(line => line.Contains(word, StringComparison.Ordinal)
                || (!Mixture().IsMatch(word)
                    && line.Split(' ').Any(w => w.Length >= ShortestStem && word.Contains(w, StringComparison.Ordinal))));
    }

    /// <summary>"Teriyaki-Sauce" and "Teriyakisosse" are one word.</summary>
    private static string Joined(string food) =>
        TraitMatcher.Fold(food.Replace("-", string.Empty, StringComparison.Ordinal)).Replace("sosse", "sauce", StringComparison.Ordinal);

    /// <summary>
    /// The sentences that may make a marinade, not the ones about a bought one or about marinating or not. What
    /// stands before a colon belongs to the sentence ("Optional: …"), also when it is a step of its own.
    /// </summary>
    private static IEnumerable<string> Sentences(string text) =>
        SentenceEnd().Split(Abbreviation().Replace(text, "$1"))
            .Where(s => !NotMade().IsMatch(s))
            .Select(s => Heading().Replace(Signs().Replace(s, " "), string.Empty).Trim());

    private static IEnumerable<string> FoodsMarinatedIn(string sentence, List<string> lines)
    {
        var signs = WithSigns(sentence, lines);
        return MarinatedFood().Matches(signs).Concat(OrderFirst().Matches(signs))
            .Select(m => TraitMatcher.Fold(m.Groups["food"].Value.Replace("-", string.Empty, StringComparison.Ordinal)));
    }

    /// <summary>
    /// "Poulet ! ~ # marinieren" for "Poulet salzen, 20 Minuten mit Öl marinieren". The times go first, so that
    /// "mit Öl und 20 Minuten" is no list of two seasonings. A seasoning that no line names stays, and with it the
    /// line as bought.
    /// </summary>
    private static string WithSigns(string sentence, List<string> lines)
    {
        var text = Time().Replace(sentence, "~");
        text = With().Replace(text, m => AreLines(m) ? "#" : m.Value);
        text = Cut().Replace(text, "~");
        text = Vessel().Replace(text, m => KnownVessel().IsMatch(Joined(m.Groups["noun"].Value)) || AreLines(m) ? "~" : m.Value);
        text = Prepare().Replace(text, "!");
        return How().Replace(text, "~");

        bool AreLines(Match match)
        {
            return match.Groups["noun"].Captures.All(c => IsLine(c.Value, lines));
        }
    }

    [GeneratedRegex(@"[.;!?]+(?=\s|$)|(?<!:\s*)\n")]
    private static partial Regex SentenceEnd();

    /// <summary>Only headings that say nothing about the step; "Tipp:" and "Variante:" stay and leave the line as bought.</summary>
    [GeneratedRegex(@"^\s*(?:(?:Schritt\s+)?\d+|(?:Für\s+)?(?:(?:das|den|die)\s+)?(?:Zubereitung|Vorbereitung|Vorbereiten|Marinade|Marinieren|Fleisch|Fisch|Poulet)|Am\s+Vor(?:tag|abend))\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    /// <summary>A marinade with a name of its own, wherever the steps mention it.</summary>
    [GeneratedRegex(@"(?<![\p{L}-])\p{L}[\p{L}-]*marinade(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BoughtMarinade();

    /// <summary>Seasonings that hold no allergen or stand for lines of the recipe.</summary>
    [GeneratedRegex("^(?:zutaten|gewuerze?n?|kraeutern?|salz|pfeffer|oel|wasser|saft|abrieb|schale|zucker)$")]
    private static partial Regex Generic();

    /// <summary>Folded; what holds more than its name says, so that a part of the name is not enough.</summary>
    [GeneratedRegex("(?:marinade|sauce|beize|dressing|paste|mischung|wuerze|gewuerz|glasur|rub|pesto|dip|mix)n?$")]
    private static partial Regex Mixture();

    [GeneratedRegex("(?:schuessel|schale|form|schrank|gefrierbeutel|tiefkuehlbeutel|zipbeutel|behaelter|dose|topf|teller|platte)$")]
    private static partial Regex KnownVessel();

    /// <summary>What joins a food to its seasoning; a describing word does not.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:in|im|mit|ohne|und|oder|an|auf|aus|vom|von|zu|zum|zur)(?!\p{L})|[,+/&()]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BesideSeasoning();

    [GeneratedRegex(@"(?<!\p{L})(ca|mind|max|min|std|stdn|evtl|ggf|bzw|gem|gek|tl|el)\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Abbreviation();

    /// <summary>Notes in brackets, and what <see cref="WithSigns"/> writes itself.</summary>
    [GeneratedRegex(@"\([^)]*\)|[~#!]")]
    private static partial Regex Signs();

    [GeneratedRegex(@"\s(?:und|oder|mit|in|bzw\.?)\s|[+/&,]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeveralFoods();

    [GeneratedRegex(@"(?<!\p{L})(?:\p{L}*marinierte?[nmrs]?|nicht|kein\p{L}*|fertig\p{L}*|gekauft\p{L}*|seine[mnrs]?|ihre[mnrs]?|eigene[mnrs]?|beiliegend\p{L}*|beigelegt\p{L}*|mitgeliefert\p{L}*|\p{L}*packung\p{L}*|aus\s+(?:de[mr]|eine[mr])\s+\p{L}*(?:beutel|tüte|glas|flasche)|alternativ|wahlweise|metzger\p{L}*|fleischer|optional|nach\s+(?:belieben|wunsch)|falls|wenn|wer)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotMade();

    [GeneratedRegex("^(?:tofu|tempeh|seitan)")]
    private static partial Regex PlantProtein();

    [GeneratedRegex(@"(?:bouillon|bruehe|fond|jus|gewuerz|wuerze|sauce|sosse|paste|fett|schmalz|kaviar|rogen|extrakt|pulver)n?$")]
    private static partial Regex Seasoning();

    /// <summary>What may stand between a kind of meat or fish and the end of its name, folded. The endings are single letters,
    /// so that a text can be read in one way only: with "en" next to "e" and "n" a long word would take minutes.</summary>
    [GeneratedRegex("^(?:brust|brueste|filet|steak|streifen|wuerfel|stueck|scheibe|schnitzel|geschnetzelte|schenkel|keule|fluegel|spiess|fleisch|hals|nacken|kotelett|ruecken|huft|hack|gulasch|voressen|braten|tranche|block|[enrs])*$")]
    private static partial Regex CutOfMeat();

    private const string Article = @"(?:(?:[Dd]as|[Dd]ie|[Dd]en|[Dd]eine?|[Dd]einen)\s+)?";

    private const string Food = @"(?<food>\p{Lu}\p{Ll}+(?:-\p{L}+)*)(?![\p{L}-])";

    private const string Number = @"[\d½¼¾][\d.,/½¼¾]*(?:\s?[-–]\s?\d+|\s+bis\s+\d+)?";

    private const string Noun = @"(?<noun>Garam\s+Masala|\p{Lu}[\p{L}-]*)(?![\p{L}-])";

    /// <summary>
    /// A seasoning behind "mit", which governs the dative: "die Zucchini" is an object of its own, and so is a
    /// noun right behind another one. The adverbs in -er look like adjectives, and so do "der" and "den", which
    /// are therefore not listed: two ways to read each word would double the time with every word.
    /// </summary>
    private const string Seasonings =
        "(?:(?:" + Number + @"|(?!(?:später|nachher|weiter|wieder|immer|über|unter|hinter|oder|aber|ausser|außer|neben)\s)\p{Ll}+e[mnr]"
        + @"|etwas|wenig|viel|frisch|fein|grob|k?g|[mcd]?l|EL|TL|Esslöffeln?|Teelöffeln?|Prisen?|Bund|Zehen?|Spritzer|Becher|Hälfte\s+de[rs]|Rest\s+de[rs])\s+)*"
        + Noun + @"(?:\s+(?:vom|von|aus)\s+(?:(?:dem|der)\s+)?" + Noun + ")?";

    /// <summary>"mit Joghurt, Ingwer und der Hälfte des Garam Masala": a comma counts only in a list that an "und" closes.</summary>
    [GeneratedRegex(@"(?<!\p{L})mit\s+" + Seasonings + @"(?:(?:,\s*" + Seasonings + @")*\s+(?:und|sowie|&)\s+" + Seasonings + ")?", RegexOptions.CultureInvariant)]
    private static partial Regex With();

    [GeneratedRegex(
        @"(?<!\p{L})(?:(?:für|ca|circa|etwa|rund|mind|mindestens|wenigstens|max|maximal|gut|bis\s+zu|während)\s+)*"
        + "(?:(?:" + Number + @"|eine?|einige|mehrere|zwei|drei|vier|fünf|sechs|zehn|zwanzig|dreissig|dreißig|halbe|halben|viertel|paar)\s+)+"
        + @"(?:Minuten?|Min|Stunden?|Viertelstunde|Stdn?|h|Tage?)(?!\p{L})"
        + @"|(?<!\p{L})(?:über\s+Nacht|[Aa]m\s+Vor(?:tag|abend)|bei\s+(?:Zimmer|Raum)temperatur)(?!\p{L})",
        RegexOptions.CultureInvariant)]
    private static partial Regex Time();

    [GeneratedRegex(@"(?<!\p{L})in\s+(?:[\p{Ll}\d.,½-]+\s+){0,4}(?:Würfel|Würfelchen|Streifen|Stücke|Stückchen|Scheiben|Tranchen)(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex Cut();

    /// <summary>"in einer Schüssel", "in der Teriyaki-Sauce", "im Kühlschrank": one noun, never "in die Pfanne".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:[Ii]n\s+(?:(?:der|dem|einer|einem)\s+)?(?:\p{Ll}+e[mnr]\s+)?|[Ii]m\s+)(?<noun>\p{Lu}[\p{L}-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex Vessel();

    [GeneratedRegex(@"(?<!\p{L})(?:[Zz]uerst|[Zz]unächst|[Dd]ann|[Dd]anach|[Aa]nschlie(?:ss|ß)end|[Nn]un|[Jj]etzt|[Ii]nzwischen|sofort|darin|damit|kurz|lange|länger|gut|gründlich|rundum|rundherum|beidseitig|trocken|zugedeckt|abgedeckt|kühl|kalt|fein|grob|klein|längs|quer)(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex How();

    /// <summary>What is done to the food before it is marinated; cooking is none of it, a cooked food is no longer marinated.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:(?:ab|aus)?(?:waschen|spülen|tupfen|trocknen)|(?:ein|klein|zu)?schneiden|würfeln|salzen|pfeffern|würzen|(?:flach)?klopfen|halbieren|vierteln|(?:zer)?teilen|parieren|einstechen|einreiben|bestreichen|beträufeln|(?:ver)?mischen|vermengen|wenden|legen|geben|auftauen)(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex Prepare();

    /// <summary>
    /// The clause starts the sentence or follows one that ends in an infinitive ("Öl und Senf <b>verrühren und</b>
    /// das Poulet darin marinieren"), so that the food is no part of another phrase ("nach dem Poulet"). One "mit"
    /// per clause: a second one ("Poulet mit Öl und Gemüse mit Essig") is said of another food.
    /// </summary>
    [GeneratedRegex(@"(?:^|(?:!|(?<!\p{L})\p{Ll}{2,}(?:en|ern|eln))(?:\s*,(?:\s*und(?!\p{L}))?|\s+und(?!\p{L})))\s*(?:~\s+)*" + Article + Food
        + @"(?![^!]*#[^!]*#)(?:\s*,|\s+und(?!\p{L})|\s+(?:~|\#|!(?![^!]*#[^!]*#)))*\s+marinieren(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex MarinatedFood();

    [GeneratedRegex(@"^(?:Mariniere|Marinieren\s+Sie)\s+" + Article + Food + @"(?:\s+[~\#])*\s*(?:$|,|und(?!\p{L}))", RegexOptions.CultureInvariant)]
    private static partial Regex OrderFirst();
}
