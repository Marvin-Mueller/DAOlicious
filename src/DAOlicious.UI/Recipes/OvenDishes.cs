using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Whether something cooks on a baking tray or in an ovenproof dish, for a step that does not name the
/// oven ("auf dem Blech 30 Minuten garen"). Only filling, greasing or resting on it needs no oven, and
/// what was fried or boiled before it went in needed the stove. Reads text folded by <see cref="StepWork"/>.
/// </summary>
internal static partial class OvenDishes
{
    /// <summary>True when the dish is named and the cooking comes with it or after it.</summary>
    internal static bool CookOn(string folded)
    {
        var filled = false;
        foreach (var clause in Boundary().Split(folded))
        {
            var dish = filled ? null : Dish().Match(clause);
            if (dish is { Success: false })
            {
                continue;
            }

            // "Cook the pasta, drain, tip into a baking dish": what stands before the comma happened elsewhere.
            var from = dish is null ? 0 : clause.LastIndexOf(", ", dish.Index, StringComparison.Ordinal) + 1;
            var here = clause[from..];
            if (!Stove().IsMatch(here) && (Verb().IsMatch(here) || Temperature().IsMatch(here) || (Duration().IsMatch(here) && !OtherTime().IsMatch(clause))))
            {
                return true;
            }

            filled = true;
        }

        return false;
    }

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    /// <summary>
    /// Where the next action starts. No comma, so that "leave to rise, covered, for 30 minutes" stays
    /// together, and neither the dot of "ca." and "Min." nor the "and" of "1 hour and 30 minutes".
    /// </summary>
    [GeneratedRegex(@"(?<!\b(?:CA|MIN|MINS|STD|HR|HRS|APPROX|APROX))\.(?=\s|$)|[;:!?]|(?<!\b(?:STUNDEN?|HOURS?|HORAS?))\s(?:UND|AND|Y)\s(?!UP TO\b|BIS ZU\b)|\b(?:DANN|DANACH|ANSCHLIESSEND|THEN|LUEGO|DESPUES)\b", Options, 200)]
    private static partial Regex Boundary();

    [GeneratedRegex(@"\b(?:BACK)?BLECH(?:E|EN|ES|S)?\b|\bBACKFORM|OFENFEST|\bBAKING (?:SHEET|TRAY|DISH|TIN)|\bBANDEJA", Options, 200)]
    private static partial Regex Dish();

    [GeneratedRegex(@"\bPFANNE|\bTOPF|\bHERD\b|\bSKILLET|\bSAUCEPAN|\bFRYING PAN|\bIN (?:A|THE) (?:\w+ )?(?:PAN|POT)\b|\bSTOVE|\bSARTEN|\bOLLA|\bCAZUELA|\bCAZO", Options, 200)]
    private static partial Regex Stove();

    /// <summary>Verb forms only: no "cookies", "cooking spray", "papel de cocina" or "Braten" as a piece of meat.</summary>
    [GeneratedRegex(
        @"\bGAREN\b|\bGAR\b|(?<!\b(?:DEN|DER|DEM|DES|EINEN) )\bBRATEN\b|\bROESTEN\b|(?<!\bZUM )\bUEBERBACK(?:EN|T)\b|(?<!\bZUM )\bGRATINIER(?:EN|T)\b|(?<!\bZUM )\bSCHMOREN\b|\bGOLD(?:BRAUN|GELB)\b"
        + @"|\bCOOK\b|\b(?:KEEP|CONTINUE|FINISH|START) COOKING\b|\bCOOKED THROUGH\b|\bBRAISE\b|\bBROIL\b|\bGRILL\b|\bGRATINATE\b|\bUNTIL (?:\w+ ){0,3}(?:COOKED|GOLDEN|BROWN|BROWNED|BUBBLING)\b"
        + @"|(?<!\b(?:DE|LA) )\bCOCIN(?:A|AR|E|AL[OA]S?)\b|\bGRATIN(?:A|AR|E|AL[OA]S?)\b|\bASA(?:R|L[OA]S?)?\b|\bDORA(?:R|L[OA]S?)?\b|\bBRASEA(?:R|L[OA]S?)?\b|\bHASTA (?:\w+ ){0,4}(?:DOR|GRATIN)", Options, 200)]
    private static partial Regex Verb();

    /// <summary>Oven heat, from 50 degrees on: dough also rises at 30.</summary>
    [GeneratedRegex(@"\b(?:[5-9]\d|\d{3})\s*(?:(?:GRAD|DEGREES?|GRADOS|C|F)\b|[\u00b0\u00ba])|\bGAS (?:MARK )?\d", Options, 200)]
    private static partial Regex Temperature();

    [GeneratedRegex(
        @"\d[\s-]*(?:MIN(?:S|UTEN?|UTES?|UTOS?)?|STD|STUNDEN?|HOURS?|HRS?|H|HORAS?)\b|\bVIERTELSTUNDE|\bDREIVIERTELSTUNDE"
        + @"|\b(?:EINE|HALBE|HALBEN|ANDERTHALB|ZWEI|DREI) STUNDEN?\b|\b(?:AN|ONE|TWO|THREE) HOURS?\b|\b(?:UNA|MEDIA|DOS|TRES) HORAS?\b"
        + @"|\b(?:ZEHN|FUENFZEHN|ZWANZIG|DREISSIG|VIERZIG|TEN|FIFTEEN|TWENTY|THIRTY|FORTY|DIEZ|QUINCE|VEINTE|TREINTA|CUARENTA) MIN", Options, 200)]
    private static partial Regex Duration();

    /// <summary>What a duration can stand for besides cooking: resting, chilling, rising, soaking, drying, kneading.</summary>
    [GeneratedRegex(
        @"\bRUHEN|\bRASTEN|\b(?:AUF)?GEHEN\b|KUEHL|\bKALT|FRIER|TROCKNEN|EINWEICH|QUELLEN|\bZIEHEN|DURCHZIEHEN|MARINIER|\bSTEHEN|\bLIEGEN|\bFEST WERDEN|TAUEN|\bBEISEITE|WARMEN ORT|KNETEN|VERRUEHR|SCHLAGEN"
        + @"|(?<!\b(?:THE|DER|DEN|DEM) )\bREST(?:ING)?\b|\bCHILL|REFRIGERAT|\bFRIDGE|\bFREEZ|\bCOOL|\bRIS(?:E|ING)\b|\bPROV(?:E|ING)\b|\bPROOF|\bSOAK|\bDRY|\bSTAND\b|\bSIT\b|\bSET\b|\bASIDE\b|\bLEAVE\b|\bFIRM|MARINAT|\bTHAW|\bDEFROST|WARM PLACE|\bKNEAD|\bMIX|\bBEAT|\bWHISK"
        + @"|\bREPOS|\bREFRIGER|\bNEVERA|\bFRIGORIF|\bENFRI|\bCONGEL|\bLEV(?:AR|E)\b|\bFERMENT|\bREMOJ|\bSECAR|\bSEQUE|\bMACER|\bMARIN|\bAMAS|\bBAT(?:E|IR)\b", Options, 200)]
    private static partial Regex OtherTime();
}
