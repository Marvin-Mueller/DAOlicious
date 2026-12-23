using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "500 g Pouletbrust, mariniert" is a bought product, unless a step of the recipe marinates it: then
/// everything in the marinade is a line of its own. Read narrowly, because a wrong yes hides an allergen:
/// the step must name this food as what is marinated, anything else leaves the line as bought.
/// </summary>
public static partial class OwnMarinade
{
    private const int ShortestStem = 4;

    /// <summary>The line's text, with a note behind it when a step of the recipe makes its marinade.</summary>
    /// <param name="canonicalName">The food.</param>
    /// <param name="rawText">The recipe line.</param>
    /// <param name="steps">The recipe's instructions.</param>
    /// <param name="isOnlyOfItsKind">
    /// Whether no other line of the recipe holds meat or fish as well, so that "das Fleisch" in a step is this line.
    /// </param>
    public static string Note(string canonicalName, string rawText, IReadOnlyList<string>? steps, Func<bool> isOnlyOfItsKind)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(rawText);
        ArgumentNullException.ThrowIfNull(isOnlyOfItsKind);
        if (steps is not { Count: > 0 }
            || !TraitMatcher.IsMarinated($"{canonicalName} {rawText}")
            || SeveralFoods().IsMatch(canonicalName))
        {
            return rawText;
        }

        var sentences = steps.SelectMany(s => SentenceEnd().Split(s ?? string.Empty)).Where(MeansThisRecipe).ToList();
        var stems = TraitMatcher.Fold(canonicalName).Split(' ')
            .Where(w => w.Length >= ShortestStem && !TraitMatcher.IsMarinated(w)).ToList();
        return sentences.Exists(s => Marinates(s, w => IsFood(w, stems)))
            || (sentences.Exists(s => Marinates(s, w => w is "fleisch" or "fisch")) && isOnlyOfItsKind())
                ? $"{rawText}, {TraitMatcher.OwnMarinadeNote}"
                : rawText;
    }

    /// <summary>"Poulet" and "Pouletbruststreifen" are both the "Pouletbrust" of the line.</summary>
    private static bool IsFood(string word, List<string> stems) =>
        word.Length >= ShortestStem
        && stems.Exists(s => s.StartsWith(word, StringComparison.Ordinal) || word.StartsWith(s, StringComparison.Ordinal));

    /// <summary>A step that speaks of the marinated product, or says not to marinate, makes no marinade.</summary>
    private static bool MeansThisRecipe(string sentence) =>
        Marinating().IsMatch(sentence) && !NotMade().IsMatch(sentence);

    private static bool Marinates(string sentence, Func<string, bool> isFood)
    {
        if (OrderFirst().Match(sentence) is { Success: true } order)
        {
            return isFood(TraitMatcher.Fold(order.Groups["food"].Value));
        }

        var verb = Marinating().Match(sentence);
        return verb.Value == "marinieren" && Noun().Matches(sentence[..verb.Index])
            .Any(n => isFood(TraitMatcher.Fold(n.Value))
                && !ForAnother().IsMatch(sentence[..n.Index])
                && IsStillTheObject(sentence[(n.Index + n.Length)..verb.Index]));
    }

    /// <summary>
    /// "Poulet <b>schneiden und mit Joghurt</b> marinieren", but not "Poulet <b>schneiden und das Gemüse</b>
    /// marinieren": behind another verb only what goes into the marinade, or how long it takes, may follow.
    /// </summary>
    private static bool IsStillTheObject(string between) =>
        OtherVerb().Matches(between) is not { Count: > 0 } verbs
        || OnlyHow().IsMatch(between[(verbs[^1].Index + verbs[^1].Length)..]);

    [GeneratedRegex(@"[.;:!?\n]+(?=\s|$)")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\s(?:und|oder|mit|in|bzw\.?)\s|[+/&,]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeveralFoods();

    [GeneratedRegex(@"(?<!\p{L})(?:marinieren|Mariniere(?:n)?)(?!\p{L})")]
    private static partial Regex Marinating();

    [GeneratedRegex(@"^\s*(?:Mariniere|Marinieren\s+Sie)\s+(?:(?:das|die|den|dein|deine|deinen)\s+)?(?<food>\p{Lu}\p{L}+)")]
    private static partial Regex OrderFirst();

    [GeneratedRegex(@"(?<!\p{L})(?:\p{L}*marinierte?[nmrs]?|nicht|kein\p{L}*|fertig\p{L}*|gekauft\p{L}*|beiliegend\p{L}*|mitgeliefert\p{L}*|optional|nach\s+(?:belieben|wunsch)|falls|wenn|wer)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotMade();

    [GeneratedRegex(@"\p{Lu}\p{L}+")]
    private static partial Regex Noun();

    /// <summary>"Für das Poulet das Gemüse marinieren".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:für|zum|zur|zu|neben|statt|anstatt|ohne|vom|von|aus)(?:\s+\p{Ll}+){0,2}\s+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForAnother();

    [GeneratedRegex(@"(?<!\p{L})\p{Ll}+(?:en|ern|eln)(?!\p{L})")]
    private static partial Regex OtherVerb();

    [GeneratedRegex(@"^(?:\s|,|und(?!\p{L})|dann(?!\p{L})|danach(?!\p{L}))*(?:$|(?:mit|in|im|darin|damit|mindestens|ca|etwa|über|für|kurz|zugedeckt)(?!\p{L})|\d)", RegexOptions.CultureInvariant)]
    private static partial Regex OnlyHow();
}
