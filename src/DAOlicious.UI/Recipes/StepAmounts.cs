using System.Text.RegularExpressions;
using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>An amount to show at an ingredient's word in a screen's text.</summary>
/// <param name="Line">Index of the ingredient line.</param>
/// <param name="Word">The word as the step writes it; it stands there exactly once.</param>
/// <param name="Before">true = "200 g Kartoffeln"; false = "die Kartoffeln (200 g)", where an amount in front would break the grammar.</param>
public sealed record StepAmount(int Line, string Word, bool Before)
{
    /// <summary>The amount as shown ("200 g"), scaled and in the device's measures.</summary>
    public string Text { get; init; } = "";

    /// <summary>Id of the sheet about the line's substitute, opened from the sentence (web); null = none.</summary>
    public string? SwapSheet { get; init; }

    /// <summary>Address of that sheet (native app); used when there is no <see cref="SwapSheet"/>.</summary>
    public string? SwapHref { get; init; }

    /// <summary>The text around the word; null when it does not stand in <paramref name="text"/> as a word of its own.</summary>
    public (string Before, string After)? SplitAt(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var at = text.IndexOf(Word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(Word, at + 1, StringComparison.Ordinal))
        {
            var end = at + Word.Length;
            if ((at == 0 || !char.IsLetter(text[at - 1])) && (end == text.Length || !char.IsLetter(text[end])))
            {
                return (text[..at], text[end..]);
            }
        }

        return null;
    }
}

/// <summary>A piece of a screen's text: a time to tap, or words with their substitutes marked.</summary>
/// <param name="Part">The piece as <see cref="StepTimers"/> cut it.</param>
/// <param name="Segments">The words as shown; empty for a time.</param>
public sealed record StepWords(StepPart Part, IReadOnlyList<AdaptedSegment> Segments);

/// <summary>
/// Which ingredient amounts the cooking mode may put into the sentence of a step
/// (docs/features/cooking-mode.md). Only where the whole line surely goes in there: a wrong amount is
/// worse than none, and what is left out here stays in the list below the step. Presentation only,
/// like <see cref="StepIngredients"/>: string matching on German, English and Spanish wording.
/// </summary>
public static partial class StepAmounts
{
    /// <summary>From this many ingredients on, a step keeps its list for ticking off beside the amounts in the sentence.</summary>
    public const int ListFrom = 4;

    /// <summary>The amounts of every screen, in the order of the lines.</summary>
    /// <param name="screens">The screens' texts.</param>
    /// <param name="ingredients">The recipe's lines.</param>
    public static IReadOnlyList<IReadOnlyList<StepAmount>> ForAll(IReadOnlyList<string> screens, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(ingredients);

        var found = screens.Select(_ => new List<StepAmount>()).ToList();
        var named = screens.Select(screen => StepIngredients.For(screen, ingredients)).ToList();
        for (var line = 0; line < ingredients.Count; line++)
        {
            var naming = Enumerable.Range(0, screens.Count).Where(n => named[n].Contains(line)).ToList();
            if (naming.Count == 0 || !IsWhole(ingredients[line]) || naming.Any(n => Part().IsMatch(StepWork.Fold(screens[n]))))
            {
                continue;
            }

            // Named again later: only what was cut or washed first is surely the same food, not a second share of it.
            var first = naming[0];
            if ((naming.Count == 1 || StepWork.OnlyCuts(screens[first]))
                && Place(screens[first], line, ingredients) is { } place)
            {
                found[first].Add(place);
            }
        }

        return found;
    }

    /// <summary>One food with one amount: no choice, no second amount, nothing said about where a share of it goes.</summary>
    private static bool IsWhole(RecipeIngredientDto line) =>
        line.Amount is > 0 && !SeveralThings().IsMatch(StepWork.Fold(LeadingAmount().Replace(line.RawText, "", 1)));

    private static StepAmount? Place(string screen, int line, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        var words = Word().Matches(screen);
        var hits = words.Where(word => StepIngredients.Names(ingredients[line], word.Value)).ToList();
        if (hits is not [var hit] || ingredients.Index().Any(other => other.Index != line && StepIngredients.Mentions(other.Item, hit.Value)))
        {
            return null;
        }

        var before = screen[..hit.Index];
        return AmountBefore().IsMatch(StepWork.Fold(before)) || NotBefore().IsMatch(StepWork.Fold(before)) || NotBehind().IsMatch(StepWork.Fold(screen[(hit.Index + hit.Length)..]))
            ? null
            : new StepAmount(line, hit.Value, NothingBefore().IsMatch(StepWork.Fold(before)));
    }

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    /// <summary>A word with its hyphens: "Kartoffel-Mix" is not "Kartoffel".</summary>
    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*(?:-\p{L}+)*", Options, RegexLimits.MatchMs)]
    private static partial Regex Word();

    /// <summary>Only a share is meant, here or in another step. "Vierteln" is cutting.</summary>
    [GeneratedRegex(
        @"HAELFTE|\bHALBE[NRMS]?\b|DRITTEL|\bVIERTEL\b|\bREST|UEBRIG|\bETWAS\b|\bWENIG|\bEINIGE|\bTEIL|\bPORTION|\bJE\b|JEWEIL|\bPRO\b|NOCHMAL|\bWEITERE|\bNACH BEDARF|\bBEISEITE|ZURUECKBEHALT|AUFHEBEN|\d\s*%"
        + @"|\bHALF\b|\bTHIRD|\bQUARTER OF|\bREMAINING|\bSOME\b|\bLITTLE\b|\bPART\b|\bEACH\b|\bPER\b|\bMORE\b|\bRESERVE|\bASIDE\b|\bANOTHER\b"
        + @"|\bMITAD|\bTERCI|\bCUARTO|\bRESTO\b|\bRESTANTE|\bPOCO|\bPARTE\b|\bCADA\b|\bMAS\b|\bRESERV", Options, RegexLimits.MatchMs)]
    private static partial Regex Part();

    /// <summary>The step says a number of its own shortly before the word ("eine Zwiebel", "2 EL Öl").</summary>
    [GeneratedRegex(
        @"(?:\d|[\u00bc-\u00be\u2150-\u215e]|\b(?:EIN|EINE|EINEN|EINER|EINEM|EINES|ZWEI|DREI|VIER|FUENF|SECHS|ACHT|ZEHN|BEIDEN?|ALLE|A|AN|ONE|TWO|THREE|FOUR|FIVE|SIX|BOTH|UN|UNA|DOS|TRES|CUATRO|CINCO|SEIS)\b)[^.,;:!?]{0,24}$", Options, RegexLimits.MatchMs)]
    private static partial Regex AmountBefore();

    /// <summary>The food is not to be used here, or stands for another ("Kein Salz zugeben", "Butter statt Öl").</summary>
    [GeneratedRegex(
        @"\b(?:KEIN(?:E[NRMS]?)?|OHNE|(?:AN)?STATT|ANSTELLE|NICHT|NIE|NO|NOT|NEVER|DON.?T|WITHOUT|INSTEAD OF|SIN|EN VEZ DEL?|EN LUGAR DEL?|NUNCA)\b[^.,;:!?]*$", Options, RegexLimits.MatchMs)]
    private static partial Regex NotBefore();

    /// <summary>"Salz noch nicht zugeben".</summary>
    [GeneratedRegex(@"^[^.,;:!?]*\b(?:NICHT|NOT)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex NotBehind();

    /// <summary>The word starts the sentence or follows a joining word, so no article or adjective has to agree with it.</summary>
    [GeneratedRegex(@"(?:^|[.,;:!?]|\b(?:UND|MIT|SOWIE|AND|WITH))\s*$", Options, RegexLimits.MatchMs)]
    private static partial Regex NothingBefore();

    [GeneratedRegex(@"\d|\b(?:UND|ODER|BZW|PLUS|DAVON|ZUM|ZUR|FUER|MIT|AND|OR|FOR|WITH|OF WHICH|PARA|CON|MAS)\b|[+/&]", Options, RegexLimits.MatchMs)]
    private static partial Regex SeveralThings();

    /// <summary>The amount a line starts with, also as a range or a mixed number.</summary>
    [GeneratedRegex(@"^\s*(?:ca\.?\s*)?[\d\u00bc-\u00be\u2150-\u215e][\d\u00bc-\u00be\u2150-\u215e.,/\s\u2013-]*", Options | RegexOptions.IgnoreCase, RegexLimits.MatchMs)]
    private static partial Regex LeadingAmount();
}
