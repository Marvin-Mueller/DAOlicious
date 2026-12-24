using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Butter, <b>vegan oder laktosefrei</b>": the cook takes one of two kinds, and the lactose-free one is made of milk.
/// Read at once, the two words would free the line of all that either of them promises, so it is read once per
/// kind as well, and the strictest reading counts: only what every kind is free of is gone.
/// </summary>
internal static partial class OfferedFreeWords
{
    /// <summary>One reading per kind the line leaves to choose, none for a line without such a choice.</summary>
    public static IEnumerable<(string Name, string Line)> ReadingsPerPick(string canonicalName, string rawText)
    {
        var picks = Math.Max(PicksIn(canonicalName), PicksIn(rawText));
        return Enumerable.Range(0, picks).Select(i =>
            (PicksIn(canonicalName) > 0 ? WithPick(canonicalName, i) : WithPickOfLine(canonicalName, rawText, i), WithPick(rawText, i)));
    }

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
            var kept = FreeStems(pick).ToHashSet(StringComparer.Ordinal);
            var others = FreeStems(choice.Value).Where(s => !kept.Contains(s) && said.Count(w => w == s) == 1).ToHashSet(StringComparer.Ordinal);
            canonicalName = FreeWordRegex().Replace(canonicalName, word => others.Contains(StemOf(word.Value)) ? pick : word.Value);
        }

        return canonicalName;
    }

    private static int PicksIn(string text) =>
        PlainChoiceRegex().Matches(text).Where(choice => IsOfOneFood(choice, text)).Select(choice => choice.Groups["pick"].Captures.Count).DefaultIfEmpty().Max();

    private static string WithPick(string text, int index) => PlainChoiceRegex().Replace(text, choice => IsOfOneFood(choice, text)
        ? PickOf(choice, index) + choice.Groups["food"].Value + string.Concat(choice.Value.Where(c => c is '(' or ')'))
        : choice.Value);

    /// <summary>
    /// The kind as it is written, "laktose-" with the end it shares with the last one. No list knows "milchfrei", and its "milch"
    /// would bring lactose to the food, so it is read as the weaker "laktosefrei".
    /// </summary>
    private static string PickOf(Match choice, int index)
    {
        var picks = choice.Groups["pick"].Captures;
        var pick = picks[Math.Min(index, picks.Count - 1)].Value;
        return MilkFreeRegex().Replace(pick[^1] == '-' ? $"{pick[..^1]}frei{EndingOf(picks[^1].Value)}" : pick, "laktosefrei");
    }

    /// <summary>
    /// In "Mehl, glutenfrei oder vegane Butter" and "vegane Butter oder laktosefreie Sahne" each word has a food of its own.
    /// "Ohne Ei/ohne Gluten" is a list of what is missing and no choice, and "glutenfreie Nudeln, wahlweise vegan" are gluten-free
    /// in any case: a "wahlweise" behind the food adds a word to the first one (<see cref="ChoiceBetween"/>).
    /// </summary>
    private static bool IsOfOneFood(Match choice, string text)
    {
        var namesFood = NamesFoodRegex().IsMatch(text, choice.Index + choice.Length);
        var isNoteOnFoodInFront = !InflectedRegex().IsMatch(choice.Groups["pick"].Captures[0].Value) && !OnlyAmountInFrontRegex().IsMatch(text.AsSpan(0, choice.Index));
        return FreeWordRegex().IsMatch(choice.Value)
            && !(namesFood && isNoteOnFoodInFront)
            && !(choice.Groups["food"].Success && (namesFood || choice.Groups["bare"].Success));
    }

    private const string And = @"\s{0,3}(?:&|\+|(?:und|sowie)(?!\p{L}))\s{0,3}";

    /// <summary>"laktose- und glutenfrei" is one kind; the "laktose-" of "laktose- oder glutenfrei" is one too.</summary>
    private const string Pick = @"(?<pick>(?:(?<!\p{L})\p{L}+-" + And + "){0,5}" + FreeWord + "(?:" + And + @"(?:\p{L}+-" + And + "){0,5}" + FreeWord
        + @"){0,5}|(?<!\p{L})(?:" + NoFood + @"|milch|ei|nuss|soja|weizen)-(?=\s{0,3}(?:,|/|oder|bzw))|" + OtherKind + ")";

    /// <summary>A kind without a free-from word: "vegan oder <b>normal</b>", "vegan oder <b>nicht</b>", "vegan oder <b>ohne Laktose</b>", "vegan oder <b>laktosearm</b>".</summary>
    private const string OtherKind = @"(?<!\p{L})(?:(?:normal|gewöhnlich|herkömmlich|konventionell|klassisch|tierisch|(?:la[ck]tose|gluten)(?:arm|reduziert))(?:e[mnrs]?)?|nicht(?=\s{0,3}(?:[,;.)]|\z|" + FreeWord + @"))|ohne\s{1,3}(?:"
        + NoFood + @"|milch|eier|ei))(?![\p{L}-])";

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

    /// <summary>"200 g (entweder) vegan oder laktosefreie Butter": no food stands in front, so the words are about the butter.</summary>
    [GeneratedRegex(@"\A" + Describing + @"(?:entweder\s{1,3})?\z", Options)]
    private static partial Regex OnlyAmountInFrontRegex();
}
