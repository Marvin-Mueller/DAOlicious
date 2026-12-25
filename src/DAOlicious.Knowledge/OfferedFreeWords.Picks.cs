using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Butter, <b>vegan oder laktosefrei</b>": the cook takes one of two kinds, and the lactose-free one is made of milk.
/// Read at once, the two words would free the line of all that either of them promises, so it is read once per
/// kind as well, and the strictest reading counts: only what every kind is free of is gone.
/// </summary>
internal static partial class OfferedFreeWords
{
    /// <summary>
    /// One reading per kind the line leaves to choose, none for a line without such a choice. No list knows "milchfrei", and
    /// its "milch" would bring lactose to the food, so it is read as "laktosefrei" and told apart by <c>MilkFree</c>.
    /// </summary>
    public static IEnumerable<(string Name, string Line, bool MilkFree)> ReadingsPerPick(string canonicalName, string rawText)
    {
        var picks = NamesPicksAsFoods(canonicalName, rawText) ? 0 : Math.Max(PicksIn(canonicalName), PicksIn(rawText));
        return Enumerable.Range(0, picks).Select(i => (
            PicksIn(canonicalName) > 0 ? WithPick(canonicalName, i) : WithPickOfLine(canonicalName, rawText, i),
            WithPick(rawText, i),
            IsMilkFree(PicksIn(rawText) > 0 ? rawText : canonicalName, i)));
    }

    /// <summary>What is left of the food when no kind is named: "nudeln" of "glutenfreie oder normale nudeln".</summary>
    public static string WithoutKinds(string text) => Tidy(LeadingJoinerRegex().Replace(KindRegex().Replace(text, " "), string.Empty));

    /// <summary>
    /// An alternative that is only a word, with the food it is said of: "alkoholfreier rotwein" for the "alkoholfreier" of
    /// "alkoholfreier oder normaler rotwein", "milchfreies bier" for the "milchfrei" of "vegetarisches bier oder milchfrei", and
    /// "rotwein, alkoholfrei" where no word tells the ending. Such a word is said of the food in front of it. With the name to look it up by, null for one that names its food.
    /// </summary>
    public static (string Name, string Text)? WithFoodOfTheLine(string alternative, string[] alternatives)
    {
        var place = Array.IndexOf(alternatives, alternative);
        IEnumerable<string> inFront = alternatives[..place].Reverse();
        IEnumerable<string> behind = alternatives[place..];
        var isNote = UninflectedRegex().IsMatch(alternative);
        var named = WithoutKinds(alternative).Length > 0 ? null
            : (isNote ? inFront.Concat(behind) : behind.Concat(inFront)).FirstOrDefault(a => WithoutKinds(a).Length > 0);
        if (named is null)
        {
            return null;
        }

        var food = WithoutKinds(named);
        var word = isNote ? alternative + AnyEndingRegex().Match(KindRegex().Match(named).Value).Value : alternative;
        return UninflectedRegex().IsMatch(word) ? (food, $"{food}, {word}") : ($"{word} {food}", $"{word} {food}");
    }

    /// <summary>
    /// Whether a swap is one product. "Nussfreie", which "nussfreie oder vegane Würstchen" leaves as an alternative, is no food, and
    /// "Vegetarisches/veganes hack" is two of them.
    /// </summary>
    public static bool NamesOneKindAtMost(string food) => KindRegex().Count(food) < 2 && WithoutKinds(food).Length > 0;

    private static bool NamesPicksAsFoods(string canonicalName, string rawText) =>
        LoadAsFoodRegex().Matches(canonicalName).Any(food => PlainChoiceRegex().Matches(rawText)
            .Any(choice => choice.Groups["pick"].Captures.Any(p => string.Equals(p.Value, food.Groups["load"].Value + "-", StringComparison.OrdinalIgnoreCase))));

    private static bool IsMilkFree(string text, int index) =>
        PlainChoiceRegex().Matches(text).Where(choice => IsOfOneFood(choice, text)).All(choice => MilkFreeRegex().IsMatch(WrittenPick(choice, index)));

    /// <summary>
    /// The parser keeps only one kind in the name of "vegane Butter (oder laktosefrei)" and of "Sahne, vegan oder laktosefrei, und
    /// Speck". A word the line says once more belongs to another food as well, so it stays.
    /// </summary>
    private static string WithPickOfLine(string canonicalName, string rawText, int index)
    {
        var said = FreeStems(rawText).ToList();
        foreach (var choice in PlainChoiceRegex().Matches(rawText).Where(choice => IsOfOneFood(choice, rawText)))
        {
            var pick = PickOf(choice, index);
            var kept = (NotRegex().IsMatch(pick) ? [] : FreeStems(pick)).ToHashSet(StringComparer.Ordinal);
            var named = FreeStems(choice.Value).ToList();
            var others = named.Where(s => !kept.Contains(s) && said.Count(w => w == s) == named.Count(w => w == s)).ToHashSet(StringComparer.Ordinal);
            canonicalName = FreeWordRegex().Replace(canonicalName, word => others.Contains(StemOf(word.Value)) ? pick : word.Value);
        }

        return canonicalName;
    }

    private static int PicksIn(string text) =>
        PlainChoiceRegex().Matches(text).Where(choice => IsOfOneFood(choice, text)).Select(choice => choice.Groups["pick"].Captures.Count).DefaultIfEmpty().Max();

    private static string WithPick(string text, int index) => PlainChoiceRegex().Replace(text, choice => IsOfOneFood(choice, text)
        ? PickOf(choice, index) + choice.Groups["food"].Value + string.Concat(choice.Value.Where(c => c is '(' or ')'))
        : choice.Value);

    private static string PickOf(Match choice, int index) => MilkFreeRegex().Replace(WrittenPick(choice, index), "laktosefrei");

    /// <summary>"Ohne Ei und Milch" and "ei- und milchfrei" as "eifrei und milchfrei", which the lists know also without a food in front.</summary>
    private static string WithWholeWords(string pick) =>
        SharedFreeRegex().Replace(
            WithoutLoadRegex().IsMatch(pick) ? LoadOfWithoutRegex().Replace(pick, load => (load.Groups["egg"].Success ? "ei" : load.Groups["load"].Value) + "frei") : pick,
            "${first}frei${end}");

    /// <summary>The kind with the end it shares with another one: "laktose-" with the last, the "vegan" of "glutenfreie Butter (oder vegan)" with the first.</summary>
    private static string WrittenPick(Match choice, int index)
    {
        var picks = choice.Groups["pick"].Captures;
        var pick = picks[Math.Min(index, picks.Count - 1)].Value;
        return WithWholeWords((pick[^1], choice.Groups["food"].Success && UninflectedRegex().IsMatch(pick)) switch
        {
            ('-', _) => $"{pick[..^1]}frei{EndingOf(picks[^1].Value)}",
            (_, true) => pick + AnyEndingRegex().Match(picks[0].Value).Value,
            _ => pick,
        });
    }

    /// <summary>
    /// In "Mehl, glutenfrei oder vegane Butter" and "vegane Butter oder laktosefreie Sahne" each word has a food of its own.
    /// "Ohne Ei/ohne Gluten" is a list of what is missing and no choice, and "glutenfreie Nudeln, wahlweise vegan" are gluten-free
    /// in any case: a "wahlweise" behind the food adds a word to the first one (<see cref="ChoiceBetween"/>). "Soja- oder laktosefreie
    /// Milch" starts with a food as well, a soy milk.
    /// </summary>
    private static bool IsOfOneFood(Match choice, string text)
    {
        var namesFood = NamesFoodRegex().IsMatch(text, choice.Index + choice.Length);
        var isNoteOnFoodInFront = !InflectedRegex().IsMatch(choice.Groups["pick"].Captures[0].Value) && !OnlyAmountInFrontRegex().IsMatch(text.AsSpan(0, choice.Index));
        return FreeWordRegex().IsMatch(choice.Value)
            && !(namesFood && (isNoteOnFoodInFront || StartsWithFood(choice)))
            && !(choice.Groups["food"].Success && (namesFood || choice.Groups["bare"].Success));
    }

    private static bool StartsWithFood(Match choice)
    {
        var picks = choice.Groups["pick"].Captures;
        return picks.Any(p => FoodStemRegex().IsMatch(p.Value)) && !picks.Any(p => LoadStemRegex().IsMatch(p.Value));
    }

    private const string And = @"\s{0,3}(?:&|\+|(?:und|sowie)(?!\p{L}))\s{0,3}";

    /// <summary>"laktose- und glutenfrei" is one kind; the "laktose-" of "laktose- oder glutenfrei" is one too.</summary>
    private const string Pick = @"(?<pick>(?:(?<!\p{L})\p{L}+-" + And + "){0,5}" + FreeWord + "(?:" + And + @"(?:\p{L}+-" + And + "){0,5}" + FreeWord
        + @"){0,5}|(?<!\p{L})(?:" + NoFood + "|" + FoodStem + @")-(?=\s{0,3}(?:,|/|oder|bzw))|" + OtherKind + ")";

    /// <summary>Foods that "-frei" is said of, but that make a food with the word behind them too: "Sojamilch", "Weizenmehl", "Milchbrötchen".</summary>
    private const string FoodStem = "(?:milch|ei|nuss|soja|weizen)";

    /// <summary>A kind without a free-from word: "vegan oder <b>normal</b>", "vegan oder <b>nicht</b>", "vegan oder <b>ohne Laktose</b>", "vegan oder <b>laktosearm</b>".</summary>
    private const string OtherKind = @"(?<!\p{L})(?:(?:normal|gewöhnlich|herkömmlich|konventionell|klassisch|tierisch|(?:la[ck]tose|gluten)(?:arm|reduziert))(?:e[mnrs]?)?|nicht(?:\s{1,3}" + FreeWord + @"|(?=\s{0,3}(?:[,;.)]|\z)))|" + WithoutLoad + @")(?![\p{L}-])";

    private const string Load = "(?:(?<egg>eiern?|ei)|(?<load>" + NoFood + "|milch))";

    private const string WithoutLoad = @"ohne\s{1,3}" + Load + "(?:(?:" + And + @"|\s{0,3}/\s{0,3})(?:ohne\s{1,3})?" + Load + @"(?![\p{L}-])){0,3}";

    private const string PickJoiner =
        @"[\s,;(–-]{0,5}(?:(?:und\s{0,3}/\s{0,3})?(?<!\p{L})(?:oder|od?\.|bzw\.?|beziehungsweise|respektive|alternativ|ersatzweise|(?<bare>wahlweise))(?!\p{L})|/)[\s,:(–-]{0,5}(?:(?:zumindest|mindestens|wenigstens|nur|eben|sonst|zur\s+not|am\s+besten)\s{1,3})?" + Filler;

    /// <summary>
    /// A word with its food behind it is a kind only of an "oder" that follows right there: "vegane Butter, laktosefrei oder
    /// glutenfrei" is vegan in any case, and only the words behind the comma are the choice.
    /// </summary>
    [GeneratedRegex(Pick + @"(?:(?<food>(?<=e[mnrs]?)(?:\s{1,3}(?!(?:und|oder|sowie|bzw|mit|ohne)(?!\p{L})|" + FreeWord + @")\p{L}[\p{L}-]{0,40}){1,3}?)|(?:\s{0,3},\s{0,3}"
        + Pick + "){0,4})(?:" + PickJoiner + Pick + "){1,4}", Options)]
    private static partial Regex PlainChoiceRegex();

    [GeneratedRegex(@"(?:-|(?<=frei|vegan|isch|lich|felt|veggie|normal|ell|arm|iert)e[mnrs]?-?)\z", Options)]
    private static partial Regex InflectedRegex();

    [GeneratedRegex(@"(?<!\p{L})milch-?frei", Options)]
    private static partial Regex MilkFreeRegex();

    [GeneratedRegex(@"\A" + WithoutLoad + @"\z", Options)]
    private static partial Regex WithoutLoadRegex();

    [GeneratedRegex(@"(?:ohne\s{1,3})?(?<!\p{L})" + Load + @"(?!\p{L})", Options)]
    private static partial Regex LoadOfWithoutRegex();

    /// <summary>The "milch-" of "milch- und eifreie", with the end it shares.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?<first>\p{L}+)-(?=" + And + @"(?:\p{L}+-" + And + @"){0,5}\p{L}+-?frei(?<end>e[mnrs]?)?(?!\p{L}))", Options)]
    private static partial Regex SharedFreeRegex();

    /// <summary>The parser reads "gluten- oder veganer Pizzateig" as "glutenteig oder veganer pizzateig", two foods with a rating each.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?<load>" + NoFood + @")(?!-|frei|arm|reduziert)\p{L}", Options)]
    private static partial Regex LoadAsFoodRegex();

    [GeneratedRegex(@"\A" + FoodStem + @"-\z", Options)]
    private static partial Regex FoodStemRegex();

    [GeneratedRegex(@"\A" + NoFood + @"-\z", Options)]
    private static partial Regex LoadStemRegex();

    [GeneratedRegex(@"\Anicht(?!\p{L})", Options)]
    private static partial Regex NotRegex();

    [GeneratedRegex(@"(?:frei|vegan|isch|lich|normal|ell|arm|iert)\z", Options)]
    private static partial Regex UninflectedRegex();

    [GeneratedRegex(@"(?<=(?:frei|vegan|isch|lich|normal|ell|arm|iert))e[mnrs]?\z", Options)]
    private static partial Regex AnyEndingRegex();

    [GeneratedRegex(Pick, Options)]
    private static partial Regex KindRegex();

    [GeneratedRegex(@"\A(?:[\s,/()]|(?:und|oder|bzw\.?|entweder)(?!\p{L}))+", Options)]
    private static partial Regex LeadingJoinerRegex();

    /// <summary>"200 g (entweder) vegan oder laktosefreie Butter": no food stands in front, so the words are about the butter.</summary>
    [GeneratedRegex(@"\A" + Describing + @"(?:entweder\s{1,3})?\z", Options)]
    private static partial Regex OnlyAmountInFrontRegex();
}
