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
                && !TakenUnnamed(screens, named, first)
                && Place(screens[first], line, ingredients) is { } place)
            {
                found[first].Add(place);
            }
        }

        return found;
    }

    /// <summary>
    /// Whether some screen may take a share of the food without naming it ("Alle Zutaten verkneten"), so that the
    /// one that does name it ("mit Mehl bestäuben") says nothing about the whole amount.
    /// </summary>
    private static bool TakenUnnamed(IReadOnlyList<string> screens, List<IReadOnlyList<int>> named, int first)
    {
        for (var n = 0; n < screens.Count; n++)
        {
            var folded = StepWork.Fold(screens[n]);

            // Cutting uses nothing up, and "the remaining ingredients" are not those named before, nor is what goes "to the dry ingredients".
            if (StepWork.UsesNothingUp(folded) || (n > first && (StepWork.OnlyCuts(screens[first]) || Remaining().IsMatch(folded))))
            {
                continue;
            }

            // "Alles" is what stands ready, unless hardly anything was named before it: then it is the whole list.
            if (FromTheList().IsMatch(folded)
                || (n < first && (StepWork.TakesEverything(screens[n]) || (named[n].Count == 0 && MakesDough().IsMatch(folded)))
                    && named.Take(n).SelectMany(lines => lines).Distinct().Count() < 2))
            {
                return true;
            }
        }

        return false;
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
        var behind = screen[(hit.Index + hit.Length)..];
        if (StepIngredients.IsWiderName(ingredients[line], hit.Value) || (IsOnlyDusted(before, behind) && !Spoons().IsMatch(ingredients[line].Unit ?? "")))
        {
            return null;
        }

        return AmountBefore().IsMatch(StepWork.Fold(before)) || NotBefore().IsMatch(StepWork.Fold(before)) || NotBehind().IsMatch(StepWork.Fold(behind))
            ? null
            : new StepAmount(line, hit.Value, NothingBefore().IsMatch(StepWork.Fold(before)));
    }

    /// <summary>
    /// Whether the food greases, dusts or is sprinkled on something, which seldom takes the whole line. The German verb
    /// ends the clause, so the first one behind the word is its own; English and Spanish put it in front.
    /// </summary>
    private static bool IsOnlyDusted(string before, string behind) =>
        DustsBefore().IsMatch(StepWork.Fold(before))
        || (VerbBehind().Match(behind) is { Success: true } verb && DustsBehind().IsMatch(StepWork.Fold(verb.Value)))
        || (SurfaceBefore().IsMatch(StepWork.Fold(before)) && RollsOut().IsMatch(StepWork.Fold(behind)));

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    /// <summary>Ingredients taken from the recipe's list without a name, in whatever group ("Teigzutaten", "die trockenen Zutaten", "all the spices").</summary>
    [GeneratedRegex(
        @"\b\w*ZUTATEN\b|\b(?:ALLEN?|DIE|DEN) (?:\w+ )?GEWUERZEN?\b|\bINGREDIENTS?\b|\b(?:ALL|THE) (?:\w+ ){0,2}SPICES\b"
        + @"|\bINGREDIENTES?\b|\bLAS (?:\w+ )?ESPECIAS\b", Options, RegexLimits.MatchMs)]
    private static partial Regex FromTheList();

    [GeneratedRegex(@"\bRESTLICHE|\bUEBRIGE|\b(?:ZU DEN|UNTER DIE) (?:\w+ )?\w*ZUTATEN\b|\b(?:TO|INTO) THE (?:\w+ )?INGREDIENTS\b|\bA LOS INGREDIENTES\b|\bREMAINING|\bREST OF\b|\bOTHER\b|\bRESTANTE|\bRESTO\b|\bDEMAS\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Remaining();

    /// <summary>"Einen Mürbeteig zubereiten.": what goes into it is not said.</summary>
    [GeneratedRegex(@"TEIG\b|\bDOUGH\b|\bBATTER\b|\bPASTRY\b|\bMASA\b", Options, RegexLimits.MatchMs)]
    private static partial Regex MakesDough();

    /// <summary>The first verb behind a food: in lower case, and no adjective, because no noun follows it.</summary>
    [GeneratedRegex(@"^[^.;:!?]*?\b\p{Ll}+n\b(?=\s*(?:$|[^\p{L}\s]|(?:und|oder|dann|danach|sowie)\b))", Options, RegexLimits.MatchMs)]
    private static partial Regex VerbBehind();

    [GeneratedRegex(@"(?:STREUEN|STAEUBEN|PUDERN|FETTEN|AUSSTREICHEN|BUTTERN|OELEN|AUSREIBEN|AUSKLEIDEN|BEPINSELN)$", Options, RegexLimits.MatchMs)]
    private static partial Regex DustsBehind();

    [GeneratedRegex(
        @"\b(?:BESTREUEN? SIE|BESTREUE|BESTAEUBEN? SIE|BESTAEUBE|(?:EIN)?FETTEN SIE|FETTE DIE|DUST(?:ED|ING)?|GREASE[DS]?|GREASING|BUTTER (?:A|THE)|SPRINKLE[DS]?|SPRINKLING|SCATTER|FLOUR (?:A|THE)|BRUSH"
        + @"|ENGRAS\w+|ESPOLVOR\w+|ENHARIN\w+|UNT(?:A|AR|E)|PINT(?:A|AR|E))\b[^.;:!?]*$", Options, RegexLimits.MatchMs)]
    private static partial Regex DustsBefore();

    [GeneratedRegex(@"\b(?:AUF|MIT|ON|WITH|SOBRE|CON)(?: (?:DEM|DER|THE|LA|EL))?\s*$", Options, RegexLimits.MatchMs)]
    private static partial Regex SurfaceBefore();

    [GeneratedRegex(@"^[^.;:!?]*(?:AUSROLLEN|AUSWALLEN|\bROLL|\bESTIR)", Options, RegexLimits.MatchMs)]
    private static partial Regex RollsOut();

    /// <summary>A spoonful or a handful named once is meant for just that ("1 EL Butter" for the tin).</summary>
    [GeneratedRegex(@"^(?:EL|TL|KL|Prisen?|Msp\.?|tbsps?|tsps?|tablespoons?|teaspoons?|cdas?|cdtas?|cucharad(?:it)?as?|Handvoll|Bund|handfuls?|bunch|manojos?)$", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex Spoons();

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
