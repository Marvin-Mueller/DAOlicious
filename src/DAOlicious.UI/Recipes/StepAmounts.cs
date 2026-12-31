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

    /// <summary>The amount without a place to break the line inside it.</summary>
    public string Unbroken => Text.Replace(' ', NoBreak);

    /// <summary>What stands between the amount and the food behind it: a bare count stays with its word.</summary>
    public char Gap => StepAmounts.IsCount(Text) ? NoBreak : ' ';

    private const char NoBreak = '\u00a0';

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
                && !IsUsedAgain(screens, first, line, ingredients)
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

    /// <summary>
    /// Whether a later screen uses this food again without its full name ("mit dem Rest bestreuen", "nochmals Öl zugeben",
    /// "Schichten wiederholen"): then this one may have taken only a part. What was only cut is still all there.
    /// </summary>
    private static bool IsUsedAgain(IReadOnlyList<string> screens, int first, int line, IReadOnlyList<RecipeIngredientDto> ingredients) =>
        !StepWork.OnlyCuts(screens[first])
        && (StepShare.IsRepeated(screens, first) || StepShare.FriesInTurns(screens, first, ingredients[line])
            || screens.Skip(first + 1).Any(screen => StepShare.UsesAgain(screen, line, ingredients)));

    /// <summary>
    /// Whether <paramref name="shown"/> can stand in front of <paramref name="word"/>: a bare count needs the word in its
    /// own number ("2 Zwiebeln", not "2 Zwiebel"). The line itself shows which form goes with which count.
    /// </summary>
    internal static bool CountFits(RecipeIngredientDto line, string word, string shown)
    {
        if (!IsCount(shown))
        {
            return true;
        }

        if (IngredientAmount.Split(line.RawText, line.Unit).Amount is not { } written || !IsCount(written))
        {
            return false;
        }

        var sameForm = Word().Matches(line.RawText).Any(m => string.Equals(m.Value, word, StringComparison.OrdinalIgnoreCase));
        return sameForm == (OneAtMost().IsMatch(written) == OneAtMost().IsMatch(shown));
    }

    /// <summary>Whether an amount is only a number, without a unit.</summary>
    internal static bool IsCount(string amount) => amount.Length > 0 && !amount.Any(char.IsLetter);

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
        return StepIngredients.IsWiderName(ingredients[line], hit.Value)
            || (IsOnlyDusted(before, behind) && !Spoons().IsMatch(ingredients[line].Unit ?? ""))
            || !StepShare.LeadsPlainlyTo(before[(before.LastIndexOfAny(SentenceEnds) + 1)..], line, ingredients)
            || StepShare.NamedTwice(before, behind, line, ingredients)
            || OnlyIfNeeded().IsMatch(StepWork.Fold(before[(before.LastIndexOfAny(SentenceEnds) + 1)..] + hit.Value + behind.Split(SentenceEnds, 2)[0]))
            || HasPurpose().IsMatch(StepWork.Fold(behind))
            || AmountBehind().IsMatch(StepWork.Fold(behind))
            || AmountBefore().IsMatch(StepWork.Fold(before)) || NotBefore().IsMatch(StepWork.Fold(before)) || NotBehind().IsMatch(StepWork.Fold(behind))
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
        || (InBefore().IsMatch(StepWork.Fold(before)) && VerbBehind().Match(behind) is { Success: true } coats && CoatsBehind().IsMatch(StepWork.Fold(coats.Value)))
        || (SurfaceBefore().IsMatch(StepWork.Fold(before)) && RollsOut().IsMatch(StepWork.Fold(behind)));

    private static readonly char[] SentenceEnds = ['.', ';', '!', '?'];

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

    [GeneratedRegex(@"(?:STREUEN|STAEUBEN|PUDERN|FETTEN|STREICHEN|TRAEUFELN|BENETZEN|GLASIEREN|BUTTERN|OELEN|MEHLEN|VERDUENNEN|AUSREIBEN|AUSKLEIDEN|PINSELN|EINREIBEN)$", Options, RegexLimits.MatchMs)]
    private static partial Regex DustsBehind();

    [GeneratedRegex(
        @"\b(?:BESTREUEN? SIE|BESTREUE|BESTAEUBEN? SIE|BESTAEUBE|(?:EIN)?FETTEN SIE|FETTE DIE|DUST(?:ED|ING)?|GREASE[DS]?|GREASING|BUTTER (?:A|THE)|SPRINKLE[DS]?|SPRINKLING|SCATTER|FLOUR (?:A|THE)|BRUSH|COAT|DREDGE|DIP|DRIZZLE|RUB|GLAZE|(?:ROLL|TOSS|TURN) (?:\w+ ){0,4}IN"
        + @"|ENGRAS\w+|ESPOLVOR\w+|ENHARIN\w+|UNT(?:A|AR|E)|PINT(?:A|AR|E)|REBOZ\w+|EMPAN\w+|ROCI\w+|PASAR POR)\b[^.;:!?]*$", Options, RegexLimits.MatchMs)]
    private static partial Regex DustsBefore();

    /// <summary>"In Mehl, Ei und Paniermehl wenden": what the food is only coated with.</summary>
    [GeneratedRegex(@"\b(?:IN|DURCH)\b[^.;:!?]*$", Options, RegexLimits.MatchMs)]
    private static partial Regex InBefore();

    [GeneratedRegex(@"(?:WENDEN|WAELZEN|TAUCHEN|TUNKEN|ZIEHEN|PANIEREN)$", Options, RegexLimits.MatchMs)]
    private static partial Regex CoatsBehind();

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
        + @"|GROSSTEIL|GROESSTENTEIL|\bMEISTE|DREIVIERTEL|\bFAST (?:ALLE|DEN|DIE|DAS|DER)|\bBIS AUF\b|\bAUSSER\b|\bAUSNAHME|\bBISSCHEN|\bEVTL\b|\bGGF\b"
        + @"|\bMOST\b|\bQUARTERS OF|\bALL BUT\b|\bALMOST ALL|\bEXCEPT|\bMAYORIA|\bCASI TOD|\bEXCEPTO|\bSALVO\b|\bMENOS\b"
        + @"|\bBEINAHE|\bNAHEZU|\bANNAEHERND|\bUEBERWIEGEND|\bMEHRHEIT|\bHAUPTSAECHLICH|GROSSENTEILS|\bEINZELNE|\bVEREINZELT|\bMEHRERE|\bMANCHE|\bDIVERSE|\bETLICHE|\bEIN PAAR\b|\bABZUEGLICH|ZURUECK(?:BEHALTEN|HALTEN|LEGEN)|AUFBEWAHR|AUFSPAR"
        + @"|\bMAJORITY|\bNEARLY|\bMOSTLY|\bMAINLY|\bSEVERAL|\bA FEW\b|\bSAVING\b|\bSAVE\b|\bKEEPING\b|\bHOLD(?:ING)? BACK|\bCASI\b|\bVARI[AO]S\b|\bALGUN|\bUN[AO]S\b|\bGUARDA"
        + @"|\bHALF\b|\bTHIRD|\bQUARTER OF|\bREMAINING|\bSOME\b|\bLITTLE\b|\bPART\b|\bEACH\b|\bPER\b|\bMORE\b|\bRESERVE|\bASIDE\b|\bANOTHER\b"
        + @"|\bMITAD|\bTERCI|\bCUARTO|\bRESTO\b|\bRESTANTE|\bPOCO|\bPARTE\b|\bCADA\b|\bMAS\b|\bRESERV", Options, RegexLimits.MatchMs)]
    private static partial Regex Part();

    /// <summary>The sentence leaves open whether, or how much of it, is used at all ("bei Bedarf Milch zugeben", "wenn der Teig klebt, ...").</summary>
    [GeneratedRegex(
        @"BEDARF\b|\bVIELLEICHT|MOEGLICHERWEISE|\bWOMOEGLICH|\bALLENFALLS|\bNOTFALL|\bANSONSTEN|\bANDERNFALLS|\bSONST\b|\bSOLLTEN?\b|\bK(?:ANN|OENNEN|OENNTEN?)\b|\bMAG\b|\bJE NACH|\bAUGENMASS"
        + @"|(?<!\bUND )\bNACH (?!UND NACH|PACKUNG|ANLEITUNG|ANWEISUNG|ANGABE|REZEPT|DE[MNR]\b|EINE[RM]\b|CA\b|ETWA\b|\d)"
        // "Ist der Teig zu fest, ...": the verb comes first, also in a clause of its own behind the comma.
        + @"|(?:^|[,(:\u2013-])\s*(?:IST|SIND|WIRD|WERDEN|HAT|HABEN|KLEBT|KLEBEN|BLEIBT|BLEIBEN|SCHMECKT|WIRKT|FEHLT|REICHT|BINDET|GERINNT|SCHEINT|BRAUCHT|LAESST|HAELT|LOEST|ZERFAELLT) (?:DE[RMN]|DIE|DAS|ES|ER|SIE|SICH)\b"
        + @"|^\s*\w+T (?:DE[RM]|DIE|DAS|ES) [^,]*,"
        + @"|(?:LOEFFEL|KELLEN?|SCHLUCK|TASSEN|TROPFEN)WEISE|\b\w*(?:GEBEN|GIESSEN|FUEGEN|ARBEITEN),? BIS\b|\bGRADUALLY"
        // "Add the milk until it is smooth", but not "add the milk and stir until it is smooth".
        + @"|\b(?:ADD|POUR|DRIZZLE|(?:WORK|KNEAD) IN|ANAD|AGREG|INCORPOR|VIERT|VERT|ECH)\w*\b(?:(?!\b(?:AND|THEN|Y|LUEGO)(?: \w+LY)? " + GoesOnWith + @"|, (?:THEN )?" + GoesOnWith + @").)*\b(?:UNTIL|HASTA)\b"
        + @"|\bAT A TIME|\bIN BATCHES|\bBY THE \w+|FUL BY \w+FUL|\b(\w+) (?:A|BY) \1\b|\b(?:EN|POR) TANDAS|\bWHEN(?:EVER)?\b|\bONCE\b|\bCUANDO\b|\bEN CUANTO|\bUNA VEZ QUE"
        + @"|\bZU (?:FEST|DICK|DUENN|TROCKEN|FEUCHT|FLUESSIG|NASS|WEICH|HART|KLEBRIG|ZAEH|SAUER|SUESS|SCHARF|KOMPAKT|BROECKELIG)|"
        + @"\bNOETIG|\bFALLS\b|\bWENN\b|\bSOFERN\b|\bEVENTUELL|\bGEGEBENENFALLS|\bOPTIONAL|BELIEBEN\b|\bNACH GESCHMACK|\bWER (?:MAG|WILL|MOECHTE)|\bSO ?VIEL|\bGENUEGEND|\bAUSREICHEND"
        + @"|\bIF\b|\bAS (?:NEEDED|DESIRED|MUCH|REQUIRED|YOU)\b|\bUNLESS\b|\bSHOULD\b|\bPERHAPS|\bMAYBE|\bPOSSIBLY|\bMAY\b|\bMIGHT\b|\bCAN\b|\bCOULD\b|\bOTHERWISE|\bIN CASE\b|\bTOO \w+|\bYOUR (?:LIKING|TASTE)|\bTO TASTE|\bENOUGH\b"
        + @"|\bSI\b|\b(?:AL?|A TU|A SU) GUSTO|\bQUIZAS?\b|\bTAL VEZ|\bPUEDEN?\b|\bDEMASIADO|\bSEGUN\b|\bOPCIONAL|\bNECESARI|\bSUFICIENTE", Options, RegexLimits.MatchMs)]
    private static partial Regex OnlyIfNeeded();

    /// <summary>The verb an "until" belongs to when the food went in before it.</summary>
    private const string GoesOnWith =
        "(?:STIR|MIX|WHISK|COOK|SIMMER|BEAT|KNEAD|BLEND|FRY|SAUTE|HEAT|BOIL|BAKE|ROAST|TOAST|TOSS|FOLD|BRING|LET|LEAVE|CHILL|REST|MASH|PUREE|PROCESS|PULSE|WAIT|COMBINE|BROWN|REDUCE"
        + @"|REMOV|REMUEV|MEZCL|BAT|COC|CUEC|AMAS|FRE|FRI|REHOG|SOFR|HERV|HIERV|DEJ|TRITUR|CALENT|CALIENT|DOR|HORNE|REDU)\w*\b(?!,)";

    private const string Units = "G|KG|MG|ML|CL|DL|L|GRAMM|GRAMS?|GRAMOS|LITER|LITROS?|EL|TL|KL|ESSLOEFFEL|TEELOEFFEL|TASSEN?|PRISEN?|STUECK|TBSPS?|TSPS?|TABLESPOONS?|TEASPOONS?|CUPS?|OZ|LBS?|CDAS?|CDTAS?|CUCHARAD(?:IT)?AS?|TAZAS?";

    /// <summary>"Ein EL", "one heaped tablespoon", "eine Handvoll".</summary>
    private const string SpelledOut =
        @"\b(?:EINE?[NRM]?|HALBE?[NRS]?|ZWEI|DREI|VIER|FUENF|SECHS|ACHT|ZEHN|AN?|ONE|HALF|TWO|THREE|FOUR|FIVE|SIX|UNA?|MEDI[AO]|DOS|TRES|CUATRO|CINCO|SEIS) (?:\w+ ){0,2}?(?:" + Units + @"|HANDVOLL|SCHUSS|HANDFUL|PUNADO)\b";

    /// <summary>
    /// The step says a number of its own right behind the word: "Butter (10 g)", "Butter, ca. 50 g,". Times and sizes
    /// are none ("Kartoffeln (2 cm gross)", "Nudeln, 8 Minuten").
    /// </summary>
    [GeneratedRegex(
        @"^\s*\([^)]*?(?>[\d\u00bc-\u00be\u2150-\u215e][\d\u00bc-\u00be\u2150-\u215e.,/\s\u2013-]*)(?!(?:CM|MM|MIN|MINUTEN?|MINUTES?|MINUTOS?|STD|STUNDEN?|HOURS?|HORAS?|SEK|SEKUNDEN|SECONDS?|SEGUNDOS|GRAD|INCH(?:ES)?)\b|[%\u00b0])"
        + @"|^(?:\s*(?:,|UND\b|AND\b|Y\b|SOWIE\b)\s*\w+){0,3}\s*\([^)]*?" + SpelledOut
        + @"|^(?:\s*(?:,|UND\b|AND\b|Y\b|SOWIE\b)\s*\w+){1,3}\s*\(\s*[\d\u00bc-\u00be\u2150-\u215e][\d\u00bc-\u00be\u2150-\u215e.,/\s\u2013-]*(?:" + Units + @")\b"
        + @"|^\s*[,:\u2013-]?\s*" + SpelledOut
        + @"|^\s*[,:\u2013-]?\s*(?:(?:CA|CIRCA|ETWA|UNGEFAEHR|RUND|ABOUT|APPROX|APPROXIMATELY|UNOS|UNAS)\b\.?\s*)?[\d\u00bc-\u00be\u2150-\u215e][\d\u00bc-\u00be\u2150-\u215e.,/\s\u2013-]*"
        + @"(?:" + Units + @")\b", Options, RegexLimits.MatchMs)]
    private static partial Regex AmountBehind();

    /// <summary>A count that takes the singular: "1", "\u00bd", "0,5".</summary>
    [GeneratedRegex(@"^(?:1|[\u00bc-\u00be\u2150-\u215e]|0[.,]\d+|1/\d+)$", Options, RegexLimits.MatchMs)]
    private static partial Regex OneAtMost();

    /// <summary>The step says a number of its own shortly before the word ("eine Zwiebel", "2 EL Öl").</summary>
    [GeneratedRegex(
        @"(?:\d|[\u00bc-\u00be\u2150-\u215e]|\b(?:EIN|EINE|EINEN|EINER|EINEM|EINES|ZWEI|DREI|VIER|FUENF|SECHS|ACHT|ZEHN|BEIDEN?|ALLE|A|AN|ONE|TWO|THREE|FOUR|FIVE|SIX|BOTH|UN|UNA|DOS|TRES|CUATRO|CINCO|SEIS)\b)[^.,;:!?]{0,24}$", Options, RegexLimits.MatchMs)]
    private static partial Regex AmountBefore();

    /// <summary>"Mehl zum Bestäuben", "cheese for the top": a share with a purpose of its own.</summary>
    [GeneratedRegex(@"^\s*(?:ZUM|ZUR|FUER|FOR|PARA)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex HasPurpose();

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
