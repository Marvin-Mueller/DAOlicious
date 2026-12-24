using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "200 g Mehl, <b>bei Bedarf glutenfrei</b>": the recipe only offers or recommends the gluten-free kind, or even says
/// it is not meant ("nicht glutenfrei"), so the food as written still holds its gluten. Such a word
/// leaves the line before anything is rated and frees nothing; the plain food and its swaps remain.
///
/// In doubt the word counts as offered, because the other reading would hide an allergen. Three
/// wordings are clear enough to stay: "evtl. vegane Butter" at the start of a line, where the
/// butter may be left out and not the "vegan" (as in structural_role.py); "glutenfreies Mehl nach
/// Bedarf" and "Mehl, glutenfrei, nach Bedarf", which are about the amount; and an alternative
/// ("oder evtl. glutenfreies Mehl"), but only where it is rated on its own (<see cref="DropFromChoice"/>).
/// </summary>
internal static partial class OfferedFreeWords
{
    /// <summary>These may leave out the whole food when they start the line.</summary>
    private const string LeavesOut = @"(?:evtl|evt|ev|event|eventuell|optional|n\.\s*b|nach\s+belieben|wer\s+(?:mag|will|möchte))";

    private const string Need =
        "(?:nötig|noetig|notwendig|erforderlich|gewünscht|gewuenscht|erwünscht|erwuenscht|gewollt|benötigt|benoetigt|möglich|moeglich|vorhanden|verfügbar|verfuegbar)";

    private const string OnRequest =
        @"(?:(?:bei|nach|auf|je\s+nach)\s+(?:bedarf|wunsch)|(?:falls|wenn|sofern)\s+(?:\p{L}+\s+)?" + Need
        + @"|im\s+bedarfsfall|notfalls|ggfs?|gegebenenfalls|wahlweise|(?:bei|falls|wenn|je\s+nach)\s+(?:einer\s+)?(?:\p{L}+-?)?(?:unverträglichkeit|unvertraeglichkeit|verträglichkeit|vertraeglichkeit|intoleranz|allergie|sensitivität|zöliakie|zoeliakie)(?:en)?(?:\s+(?:hat|haben|vorliegt|besteht))?"
        + @"|für\s+(?:veganer|vegetarier|allergiker)(?:innen)?)";

    /// <summary>"glutenfrei, auch vegan" and "und auch vegan" add a second certain word instead of offering one.</summary>
    private const string AlsoOffered = @"(?=auch)(?<!(?<!\p{L})(?:und|als|sowie)\s{1,3}|" + FreeWord + @"\s{0,3},\s{0,3})auch";

    private const string InFront = "(?<leavesOut>" + LeavesOut + ")|" + OnRequest + "|gerne?|" + AlsoOffered;

    /// <summary>In front of a free-from word a recommendation offers too: "Mehl, am besten glutenfrei" is flour of any kind.</summary>
    private const string InFrontOfFree = InFront + "|(?<advice>(?:" + Recommended + ")" + Suits + AlsoRecommended + ")";

    private const string Behind =
        "(?:" + LeavesOut + "|" + OnRequest + "|(?:(?:ist|sind|wird|w(?:ä|ae)re)\\s+)?(?:" + Recommended + ")" + NamesNoProduct + "|(?:auch\\s+)?(?:möglich|moeglich)|geht\\s+auch|nicht\\s+(?:zwingend\\s+)?" + Need + ")";

    /// <summary>"Hackfleisch, vegan (Empfehlung: Rügenwalder)" says which one to buy; that it is a vegan one stays certain. The dot of "mögl. frisch" ends no note either.</summary>
    private const string NamesNoProduct = @"(?!(?:\.?\s{0,3}:|(?<=gl|sw)\.)\s{0,3}[\p{L}\d])";

    /// <summary>What may stand between "bei Bedarf" and the word: "bei Bedarf <b>durch eine</b> vegane".</summary>
    private const string Filler =
        @"(?:(?:auch|bitte|gerne?|lieber|einfach|unbedingt|zwingend|rein|eine?[mnrs]?|d(?:ie|as|er|en|em)|zu|zur|in|durch|gegen|mit|als|auf|ganz|g(?:ä|ae)nzlich|komplett|vollst(?:ä|ae)ndig|v(?:ö|oe)llig|(?:ein)?mal|gut|gleich|sogar)\s+){0,5}";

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

    private const string JoinerOrBut = @"\s{0,3}(?:(?:,\s{0,3})?aber(?!\p{L})|,|" + CloseJoiner + @")\s{0,3}";

    /// <summary>The joiner of "vegane und evtl. glutenfreie Kekse" or "normale oder ggf. glutenfreie Nudeln", which joins nothing once the offer is gone.</summary>
    private const string JoinedToFree = "(?:(?<=" + FreeWord + @"|(?<!\p{L})normale[mnrs]?)" + JoinerOrBut + ")?";

    /// <summary>
    /// What makes two free-from words a choice, "vegan <b>oder</b> evtl. laktosefrei": unlike behind an "und" the
    /// cook may leave the first one too. "wahlweise" says so alone, unless an "und" stands in front of it or a
    /// food between the two ("glutenfreie Nudeln, wahlweise vegan").
    /// </summary>
    private const string ChoiceBetween = @"[\s,;()–-]{0,5}(?:(?:und\s?/\s?)?(?:(?<!\p{L})(?:oder|bzw\.?|beziehungsweise|alternativ|ersatzweise)(?!\p{L})|/)[\s,:(–-]{0,5}|(?<bare>(?=wahlweise)))";

    private const string NotMeant = @"nicht|keine?[mnrs]?|nie(?:mals)?|auf\s+keinen\s+fall";

    /// <summary>"am besten ohne Ei" is what the recipe would like, not what the pack holds.</summary>
    private const string Preferred =
        @"m(?:ö|oe)glichst|am\s+(?:aller)?(?:besten|liebsten)|besser|lieber|eher|bevorzugt|idealerweise|optimalerweise|im\s+idealfall|vorzugsweise|nach\s+m(?:ö|oe)glichkeit";

    /// <summary>What the cook of the recipe takes is advice as well: "Mehl, ich nehme glutenfreies".</summary>
    private const string Recommended = Preferred
        + @"|m(?:ö|oe)gl(?=\.)|vorzugsw(?=\.)|bevorzugterweise|(?:optimal|ideal|empfehlenswert)(?:\s+(?:ist|sind|w(?:ä|ae)ren?))?|empfohlen(?:erweise)?|empfehlung"
        + @"|(?:ich|wir)\s+(?:nehmen?|verwenden?|benutzen?|empfehlen?)|bei\s+(?:mir|uns)";

    /// <summary>"am besten <b>eignet sich</b> glutenfreies", "ich nehme <b>immer</b> glutenfreies".</summary>
    private const string Suits = @"(?:\s{1,3}(?:ist|sind|w(?:ä|ae)ren?|passt|nimmt\s{1,3}(?:man|ihr)|eigne[nt]\s{1,3}sich|immer|stets|meist(?:ens)?|gerne?))?";

    /// <summary>"am besten <b>frisch und</b> glutenfrei" and "am besten <b>feines</b> glutenfreies" recommend both. Only words that name no food: they go with the offer.</summary>
    private const string AlsoRecommended = @"(?:[.:]?\s{1,3}(?:(?:bio|öko|oeko|frisch|regional|saisonal|hochwertig|fein|grob|zart|mild|natur|griechisch|(?:selbst|haus)\s?ge(?:macht|backen))(?:e[mnrs]?)?|\d[\d.,]{0,3}\s?%(?:\s{1,3}fett)?)(?:\s{1,3}(?:und|oder|sowie|bzw\.?|&))?(?=\s{1,3}\p{L}))?";

    /// <summary>A wish has to stand right in front of its "ohne": in "selbst gemacht am besten, ohne Sellerie" it speaks of something else.</summary>
    private const string Wished = "(?:(?:" + Preferred + @")\s+|\((?:" + Preferred + @")\)\s*)" + Filler;

    private const string OfferGap = @")\.?(?:\s*\)\s*|[\s:,(–-]+)" + Filler;

    /// <summary>Loads that are no food: "Laktose-" in front of "und glutenfrei" can only mean lactose-free.</summary>
    private const string NoFood = "(?:laktose|lactose|milchzucker|gluten|fru[kc]tose|fruchtzucker|histamin|sorbit(?:ol)?|[kc]asein|allergene?n?)";

    /// <summary>What an offered "ohne" adds nothing for: a load, or a part of the food itself ("Hackfleisch, evtl. ohne Fett", "Lachs, evtl. ohne Knochen").</summary>
    private const string NotAdded = "(?:" + NoFood + "|" + BodyPart + "|fett(?:rand|schicht)?|innereien|milcheiwei(?:ß|ss))";

    /// <summary>"Fleisch, evtl. ohne Haut und Knochen": the bone is no meat of another animal next to it.</summary>
    private const string BodyPart = "(?:haut|knochen)";

    private const string OhneFood = @"ohne(?!\p{L}|\s+" + NotAdded + @"(?!\p{L}))";

    private const string PickAmount = @"(?<amount>\d[\d\s.,/½¼¾–-]{0,9}\p{L}{1,12}\.?\s{1,3})?";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>"vegane oder normale Butter": the plain food is as good as the free one, so the line may bring all it holds.</summary>
    [GeneratedRegex(FreeWord + @"\s*(?:oder|bzw\.?|/)\s*(?=(?:normal|gewöhnlich|herkömmlich)e[mnrs]?(?!\p{L}))", Options)]
    private static partial Regex FreeOrPlain();

    /// <summary>The name and the line without the words that are only offered.</summary>
    public static (string Name, string Line) Drop(string canonicalName, string rawText)
    {
        (canonicalName, rawText) = (FreeOrPlain().Replace(canonicalName, string.Empty), FreeOrPlain().Replace(rawText, string.Empty));
        var line = DropFrom(rawText, CutOffIn(canonicalName));
        return (DropFrom(canonicalName, OfferedIn(rawText, line, line)), line);
    }

    /// <summary>
    /// The name of an either-or line whose alternatives are rated one by one: in "Haferflocken oder ggf.
    /// glutenfreie Haferflocken" whoever picks the second one takes the gluten-free kind, so the words
    /// that start an alternative stay. This goes by the name, where the parser has already turned "/",
    /// "bzw." and "(oder ...)" into " oder ". Any other name is read as in <see cref="Drop"/>.
    /// </summary>
    public static string DropFromChoice(string canonicalName, string rawText)
    {
        var parts = ChoiceRegex().Split(canonicalName);
        var line = DropFrom(rawText);
        if (parts.Length < 2)
        {
            return DropFrom(canonicalName, OfferedIn(rawText, line, line));
        }

        var inFront = LineChoiceRegex().Match(line) is { Success: true } word ? word : LineSlashRegex().Match(line);
        var first = DropFrom(parts[0], OfferedIn(rawText, line, inFront.Success ? line[..inFront.Index] : line));
        var offered = OfferedIn(rawText, line, line);
        return string.Join(" oder ", parts.Skip(1).Select(part => DropBehindPick(part, offered)).Prepend(first));
    }

    /// <summary>
    /// An alternative of an either-or line without the word that offers it: in "Mehl oder ggf.
    /// glutenfreies Mehl" the cook who takes the second one takes gluten-free flour.
    /// </summary>
    public static string WithoutOffer(string alternative) => LeadingOfferRegex().Replace(alternative, "${amount}");

    /// <summary>
    /// The other ways to read a line that offers to leave something out, none for any other line. "Tomaten, evtl. ohne Haut
    /// und Speck" is read with a certain "ohne Haut und Speck", and as "ohne Haut mit Speck": whether the bacon still belongs
    /// to what may be left out is open, and an offer to leave it out means that the recipe has it. So it is read as
    /// "mit oder ohne Haut" too: "Reis (evtl. ohne Butter)" may hold butter, which nothing else on the line says.
    /// </summary>
    public static IEnumerable<(string Name, string Line)> OtherReadings(string canonicalName, string rawText) =>
        !OfferedExclusionRegex().IsMatch(rawText) && !OfferedExclusionRegex().IsMatch(canonicalName) ? [] :
        [
            (InFrontOfOhneRegex().Replace(canonicalName, " "), InFrontOfOhneRegex().Replace(rawText, m => WithCutOff(m, " ", CutOffIn(canonicalName)))),
            (WithAddedFoods(canonicalName, string.Empty), WithAddedFoods(rawText, CutOffIn(canonicalName))),
            (NameAsOptional(canonicalName, rawText), AsOptional(rawText, CutOffIn(canonicalName))),
        ];

    /// <summary>
    /// The parser writes the comma of "Butter, auch ohne Salz" as an "und", and only the line tells that from the certain
    /// "glutenfrei, auch ohne Nüsse", whatever else the line offers.
    /// </summary>
    private static string NameAsOptional(string canonicalName, string rawText) =>
        (AlsoOhneRegex().Count(rawText) > OfferedAlsoOhneRegex().Count(rawText) ? OfferedOhneRegex() : OfferedOhneInNameRegex())
            .Replace(canonicalName, AddingWords.OptionalMark);

    /// <summary>
    /// The parser ends the food of "Nudeln oder je nach Wunsch glutenfreie Nudeln mit Speck" behind the "je". The line of
    /// such a name keeps that word when it loses the offer: <see cref="FoodNotes"/> reads nothing from a line that
    /// does not hold every word of the name, and the bacon stands only in the line.
    /// </summary>
    private static string CutOffIn(string canonicalName) => CutOfferRegex().IsMatch(canonicalName) ? " je " : string.Empty;

    private static string WithCutOff(Match offer, string rest, string cutOff) =>
        cutOff.Length > 0 && EachRegex().IsMatch(offer.Value) && !EachRegex().IsMatch(rest) ? rest + cutOff : rest;

    private static string WithAddedFoods(string text, string cutOff) =>
        InFrontOfOhneRegex().Match(text) is { Success: true } offer
            ? InFrontOfOhneRegex().Replace(text[..offer.Index] + JoinerBehindExclusionRegex().Replace(text[offer.Index..], " mit "), m => WithCutOff(m, " ", cutOff))
            : text;

    private static string DropBehindPick(string part, Dictionary<string, string> offered)
    {
        var word = PickRegex().Match(part);
        var pick = part[word.Length..];

        // "Reis oder wahlweise veganer Reis mit Speck": as part of the pick the word would free the bacon as well.
        return (LeadingOfferRegex().IsMatch(part) && !IsOneFood(pick), pick) switch
        {
            (true, _) => DropFrom(word.Groups["amount"].Value + pick.TrimStart(), offered),
            (_, "") => part,
            _ => $"{part[..word.Length]} {DropFrom(pick, offered).TrimStart()}".TrimStart(),
        };
    }

    /// <summary>
    /// The parser drops the "evtl." of "200 g evtl. glutenfreies Mehl" from the name, so the name also
    /// loses a word that the line offers and does not say for certain.
    /// </summary>
    private static Dictionary<string, string> OfferedIn(string rawText, string line, string certain)
    {
        if (line == rawText)
        {
            return [];
        }

        var weaker = WeakerIn(rawText);
        return FreeStems(rawText).Except(FreeStems(certain)).ToDictionary(s => s, s => weaker.GetValueOrDefault(s, string.Empty), StringComparer.Ordinal);
    }

    /// <summary>The offered words go; one that the line replaced by a weaker word ("vegan" by "vegetarisch") is replaced here too.</summary>
    private static string DropFrom(string name, Dictionary<string, string> offered)
    {
        var text = DropFrom(name);
        if (offered.Count == 0)
        {
            return text;
        }

        var said = FreeStems(text).ToHashSet(StringComparer.Ordinal);
        var rest = OneOfferRegex().Replace(text, m =>
            offered.TryGetValue(StemOf(m.Groups["word"].Value), out var weaker) ? Instead(m, weaker) : Kept(m));
        var tidy = rest == text ? text : Tidy(rest);
        return tidy.Length > 0 ? tidy : text;

        // Without the "oder" behind it when the last word goes.
        string Kept(Match word)
        {
            var next = word.NextMatch();
            var isLast = next.Success && next.Index == word.Index + word.Length && next.Groups["then"].Length == 0;
            return isLast && offered.ContainsKey(StemOf(next.Groups["word"].Value)) ? word.Value[..^word.Groups["then"].Length] : word.Value;
        }

        string Instead(Match offer, string weaker)
        {
            return weaker.Length == 0 || said.Contains(weaker) ? " " : $" {weaker}{EndingOf(offer.Groups["word"].Value)} ";
        }
    }

    private static string DropFrom(string text, string cutOff = "")
    {
        // Before the offers go: an offered "ohne Ei" ends where the line adds a food again ("ohne Ei inkl. Speck").
        var respelled = AddingWords.Respell(text);
        var whole = SharedFirstPartRegex().Replace(respelled, WithItsOwnEnd);
        var chosen = OfferedChoiceRegex().Replace(whole, m => WithCutOff(m, WithoutCertainty(m, whole), cutOff));
        var meant = NegatedRegex().Replace(chosen, " ");
        var certain = InFrontRegex().Replace(meant, m => IsClear(m, meant) ? m.Value : WithCutOff(m, " ", cutOff));
        var rest = BehindRegex().Replace(certain, m => IsAmount(m, certain) ? m.Value : WithCutOff(m, " ", cutOff));
        var tidy = rest == respelled ? text : Tidy(rest);
        return tidy.Length > 0 ? tidy : text;
    }

    /// <summary>
    /// "Laktose- und evtl. glutenfreie Kekse" are lactose-free ones, so the first part gets the end it
    /// shares with the offer. Behind a food ("Weizen- und evtl. glutenfreie Nudeln") the end is the noun.
    /// </summary>
    private static string WithItsOwnEnd(Match first) =>
        first.Groups["nofood"].Success && first.Groups["frei"].Success
            ? $"{first.Groups["first"].Value}frei{first.Groups["end"].Value}{first.Groups["joiner"].Value}"
            : first.Groups["first"].Value + "- ";

    /// <summary>
    /// Only what both words promise stays (<see cref="SharedBy"/>). Otherwise neither word of "Butter (vegan oder evtl. laktosefrei)" or "vegane oder evtl. glutenfreie Kekse" is
    /// certain, so both go; brackets stay in pairs. In "Mehl, glutenfrei oder ggf. glutenfreie Haferflocken"
    /// the second one belongs to another food, so only its offer goes, and "vegane Butter oder evtl. veganes
    /// Hack" are two foods; "vegane Butter oder evtl. laktosefreie" is one.
    /// </summary>
    private static string WithoutCertainty(Match choice, string text) =>
        (NamesFood: NamesFoodRegex().IsMatch(text, choice.Index + choice.Length), Food: choice.Groups["food"].Value) switch
        {
            (true, { Length: > 0 }) => choice.Value,
            (true, _) when !choice.Groups["not"].Success && !choice.Groups["inFront"].Success =>
                $"{choice.Groups["first"].Value} oder {choice.Groups["free"].Value}",
            (_, var food) when SharedBy(choice, text) is { Count: > 0 } shared =>
                $"{BeforeTheWords(choice)}{Written(shared, choice)}{food} {string.Concat(choice.Value.Where(c => c is '(' or ')'))} ",
            (_, { Length: > 0 }) when choice.Groups["bare"].Success && !IsInANote(choice, text) => choice.Value,
            (_, var food) => $"{food} {string.Concat(choice.Value.Where(c => c is '(' or ')'))} ",
        };

    /// <summary>True where the words in front are about a food that may be left out, about its amount or about something else.</summary>
    private static bool IsClear(Match offer, string text) =>
        (AmountInFrontRegex().IsMatch(offer.Value) && IsOutsideBrackets(offer.Index, text))
        || (offer.Groups["advice"] is { Success: true } advice && IsAboutTheWordsInFront(advice, text))
        || (offer.Groups["leavesOut"].Success
            && !text.Take(offer.Index).Any(char.IsLetterOrDigit)
            && NamesFoodRegex().IsMatch(text, offer.Groups["free"].Index + offer.Groups["free"].Length));

    /// <summary>
    /// Only advice that starts its part of the line may reach over the comma behind it: "Mehl, am besten, glutenfrei". In
    /// "Brot, selbst gebacken am besten, glutenfrei" it speaks of the words in front of it, and the bread is gluten-free.
    /// </summary>
    private static bool IsAboutTheWordsInFront(Group advice, string text) =>
        text.AsSpan(advice.Index + advice.Length).TrimStart(". ") is [',' or ')', ..]
        && text.AsSpan(0, advice.Index).TrimEnd() is [.., not (',' or ';' or ':' or '(' or '–' or '-')];

    /// <summary>"Mehl, glutenfrei, nach Bedarf": behind a comma of its own, outside a note in brackets, it says how much.</summary>
    private static bool IsAmount(Match offer, string text) =>
        offer.Groups["amount"].Success && IsOutsideBrackets(offer.Groups["amount"].Index, text);

    private static bool IsOutsideBrackets(int index, string text)
    {
        var before = text.AsSpan(0, index);
        return before.LastIndexOf('(') <= before.LastIndexOf(')');
    }

    private static IEnumerable<string> FreeStems(string text) => FreeWordRegex().Matches(text).Select(m => StemOf(m.Value));

    private static string StemOf(string freeWord) => EndingRegex().Replace(TraitMatcher.Fold(freeWord), string.Empty);

    /// <summary>Also joins "Vollkorn- Nudeln" and takes the "und" away that has nothing behind it any more.</summary>
    private static string Tidy(string text) =>
        LooseEndRegex().Replace(SplitCompoundRegex().Replace(SpacesRegex().Replace(text, " "), string.Empty), string.Empty).Trim();

    [GeneratedRegex(@"(?<first>(?<!\p{L})(?:(?:" + InFrontOfFree + "|" + NotMeant + OfferGap + ")?(?<words>" + SharedFree + FreeWord + "(?:" + Joiner + SharedFree + FreeWord + @"){0,5})(?<inFront>(?<=e[mnrs]?)(?<food>(?:\s{1,3}(?!(?:und|oder|sowie|bzw|mit|ohne)(?!\p{L}))\p{L}[\p{L}-]{0,40}){1,3}?)?)?)"
        + ChoiceBetween + "(?:" + InFrontOfFree + "|(?<not>" + NotMeant + ")" + OfferGap + FreeWords, Options)]
    private static partial Regex OfferedChoiceRegex();

    [GeneratedRegex(JoinedToFree + @"(?<!\p{L})(?:" + Wished + Without + "|(?:" + InFront + OfferGap + Without + "|(?:" + InFrontOfFree + OfferGap + FreeWords + ")", Options)]
    private static partial Regex InFrontRegex();

    /// <summary>Not the "/" of "1/2" or "mit/ohne", and not in front of another "ohne" or of the "vegan" that ends "ohne Salz, glutenfrei und vegan".</summary>
    [GeneratedRegex(@"\s{0,3}(?:(?<!\d|mit)/(?!\d)|[&+;]|(?<=\s)[–-](?=\s)|(?<!\p{L})(?:und|oder|sowie|bzw|beziehungsweise|u)(?!\p{L})\.?)\s{0,3}(?:mit(?![\p{L}/])\s{0,3})?(?!ohne(?!\p{L})|" + SharedFree + FreeWord + @"\s{0,3}(?:[,;()]|\z|" + CloseJoiner + ")|" + BodyPart + @"(?![\p{L}-]))(?=[\p{L}\d(])", Options)]
    private static partial Regex JoinerBehindExclusionRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:" + Wished + "|(?:" + InFront + "|" + NotMeant + OfferGap + @")(?=ohne(?!\p{L}))", Options)]
    private static partial Regex OfferedExclusionRegex();

    /// <summary>With every "auch": the parser writes the comma of "Butter, auch ohne Salz" as an "und", which makes it look certain.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:" + Wished + "|(?:" + InFront + "|auch|" + NotMeant + OfferGap + @")(?=ohne(?!\p{L}))", Options)]
    private static partial Regex InFrontOfOhneRegex();

    /// <summary>Not "evtl. ohne Gluten": that is no food, and whatever holds it is rated by its own name.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:" + Wished + "|(?:" + InFront + "|" + NotMeant + OfferGap + ")" + OhneFood, Options)]
    private static partial Regex OfferedOhneRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:" + Wished + "|(?:" + InFront + "|auch|" + NotMeant + OfferGap + ")" + OhneFood, Options)]
    private static partial Regex OfferedOhneInNameRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:auch" + OfferGap + @"ohne(?!\p{L})", Options)]
    private static partial Regex AlsoOhneRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:" + AlsoOffered + OfferGap + @"ohne(?!\p{L})", Options)]
    private static partial Regex OfferedAlsoOhneRegex();

    [GeneratedRegex(JoinedToFree + @"(?<!\p{L})(?:" + NotMeant + OfferGap + "(?:" + Without + "|" + NegatedWords + ")", Options)]
    private static partial Regex NegatedRegex();

    /// <summary>"ggf. ", "- bei Bedarf - " or "200 g ggf. " in front of the free-from word that starts an alternative.</summary>
    [GeneratedRegex(@"\A" + PickAmount + @"[^\p{L}\d]{0,5}(?:" + InFrontOfFree + OfferGap + "(?=" + SharedFree + FreeWord + ")", Options)]
    private static partial Regex LeadingOfferRegex();

    [GeneratedRegex(@"\A" + PickAmount + @"[^\p{L}\d]{0,5}(?:(?:" + InFrontOfFree + OfferGap + ")?" + FreeWords, Options)]
    private static partial Regex PickRegex();

    /// <summary>
    /// The " oder " between two foods, not the one inside "glutenfreie oder vegane Kekse" or "laktose- oder
    /// glutenfrei". A " / " the parser leaves in front of a third food is none.
    /// </summary>
    [GeneratedRegex("(?<!" + FreeWord + @"|\p{L}-) oder | oder (?!(?:(?:" + InFrontOfFree + OfferGap + ")?" + SharedFree + FreeWord + ")", Options)]
    private static partial Regex ChoiceRegex();

    [GeneratedRegex(@"(?<!\p{L})(?:oder|alternativ|ersatzweise|bzw\.?)(?!\p{L})", Options)]
    private static partial Regex LineChoiceRegex();

    [GeneratedRegex(@"(?<!\d)/(?!\d)")]
    private static partial Regex LineSlashRegex();

    [GeneratedRegex(@"(?<!\p{L})(?<first>(?<nofood>" + NoFood + @")|\p{L}+)-(?<joiner>" + JoinerOrBut + ")(?=(?:" + InFrontOfFree + "|" + NotMeant + OfferGap
        + SharedFree + @"(?:\p{L}+-?(?<frei>frei)(?<end>e[mnrs]?)?(?!\p{L})|" + FreeWord + "))", Options)]
    private static partial Regex SharedFirstPartRegex();

    [GeneratedRegex(@"\Anach\s+(?:bedarf|belieben)\s*,", Options)]
    private static partial Regex AmountInFrontRegex();

    [GeneratedRegex(@"(?<=\p{L}-) (?!(?:und|oder|sowie|bzw|aber)(?!\p{L}))(?=\p{L})", Options)]
    private static partial Regex SplitCompoundRegex();

    [GeneratedRegex(@"(?: ?(?:,|/|&|\+|(?<!\p{L})(?:und|oder|sowie|bzw\.?|aber))){1,3} ?\z", Options)]
    private static partial Regex LooseEndRegex();

    /// <summary>Only up to the end of the note: "Nudeln (glutenfrei), bei Bedarf mehr" are gluten-free.</summary>
    [GeneratedRegex(FreeWords + @"(?:(?<amount>\s*,\s*(?=nach\s+(?:bedarf|belieben)))|[\s:,(–-]+)" + Behind + @"(?!\p{L})\.?(?=\s*(?:[,;.:)]|\z|(?:verwenden|nehmen|benutzen|kaufen)(?!\p{L})))", Options)]
    private static partial Regex BehindRegex();

    [GeneratedRegex(FreeWord, Options)]
    private static partial Regex FreeWordRegex();

    /// <summary>One free-from word with its shared first parts ("laktose- und glutenfreies") and what joined it to the others.</summary>
    [GeneratedRegex("(?:(?<=" + FreeWord + ")" + Joiner + ")?" + SharedFree + "(?<word>" + FreeWord + ")(?<then>" + Joiner + "(?=" + SharedFree + FreeWord + "))?", Options)]
    private static partial Regex OneOfferRegex();

    /// <summary>The food behind "vegane" or "laktose- und glutenfreie"; the bare "vegan" names none.</summary>
    [GeneratedRegex(@"\G(?:(?<=e[mnrs]?)\s+|(?<=-))\p{L}", Options)]
    private static partial Regex NamesFoodRegex();

    [GeneratedRegex(@"(?<=(?:frei|vegan|isch|lich|felt))e[mnrs]?\z", RegexOptions.CultureInvariant)]
    private static partial Regex EndingRegex();

    [GeneratedRegex(@"(?<!\p{L})je\s+nach(?!\p{L})", Options)]
    private static partial Regex EachRegex();

    [GeneratedRegex(@"(?<!\p{L})je(?!\p{L}|\s+nach(?!\p{L}))", Options)]
    private static partial Regex CutOfferRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
