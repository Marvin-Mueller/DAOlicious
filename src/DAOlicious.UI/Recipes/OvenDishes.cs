using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Whether something cooks on a baking tray or in an ovenproof dish, for a step that does not name the
/// oven ("auf dem Blech 30 Minuten garen"). Only filling, greasing or resting on it needs no oven, and
/// what was fried or boiled before it went in needed the stove. A guess: a step that names the oven
/// keeps its wait whatever comes out here. Reads text folded by <see cref="StepWork"/>.
/// </summary>
internal static partial class OvenDishes
{
    /// <summary>Reads a step's text; <paramref name="filled"/>: the food is on the tray since an earlier screen.</summary>
    /// <returns>Whether it cooks on the tray here, and whether food is on it afterwards.</returns>
    internal static (bool Cooks, bool Filled) Read(string folded, bool filled = false)
    {
        var greased = false;
        foreach (var clause in Boundary().Split(folded))
        {
            var dish = Dish().Match(clause);
            var ready = dish.Success && OnlyReady().IsMatch(clause);
            greased |= ready;
            filled |= (dish.Success && !ready) || (greased && OnIt().IsMatch(clause));

            if (filled && CooksIn(clause, dish.Success ? dish.Index : 0))
            {
                return (true, true);
            }
        }

        return (false, filled);
    }

    /// <param name="clause">One action, with food on the tray.</param>
    /// <param name="dish">Where it names the tray, 0 when an earlier clause did.</param>
    private static bool CooksIn(string clause, int dish)
    {
        // "Cook the pasta, drain, tip into a baking dish": what stands before the comma happened elsewhere.
        var here = clause[(clause.LastIndexOf(", ", dish, StringComparison.Ordinal) + 1)..];
        return !Stove().IsMatch(here)
            && (Verb().IsMatch(here) || Temperature().IsMatch(clause) || (Duration().IsMatch(here) && !Rest().IsMatch(clause) && !Handwork().IsMatch(here)));
    }

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    /// <summary>
    /// Where the next action starts. No comma, so that "leave to rise, covered, for 30 minutes" stays
    /// together, and neither the dot of "ca." and "Min." nor the "and" of "1 hour and 30 minutes".
    /// </summary>
    [GeneratedRegex(@"(?<!\b(?:CA|MIN|MINS|STD|HR|HRS|APPROX|APROX))\.(?=\s|$)|[;:!?]|(?<!\b(?:STUNDEN?|HOURS?|HORAS?))\s(?:UND|AND|Y)\s(?!UP TO\b|BIS ZU\b)|\b(?:DANN|DANACH|ANSCHLIESSEND|THEN|LUEGO|DESPUES)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Boundary();

    [GeneratedRegex(@"\b(?:BACK)?BLECH(?:E|EN|ES|S)?\b|\bBACKFORM|\b(?:AUFLAUF|GRATIN)FORM|OFENFEST|\bBAKING (?:SHEET|TRAY|DISH|TIN)|\bCASSEROLE DISH|\bBANDEJA", Options, RegexLimits.MatchMs)]
    private static partial Regex Dish();

    /// <summary>The tray is greased, lined or taken out, without food on it. "Auf ein gefettetes Blech legen" is none of these.</summary>
    [GeneratedRegex(
        @"\b(?:EIN)?FETTEN?\b|\b(?:EIN)?(?:BUTTERN|OELEN)\b|\bBUTTERE\b|PAPIER (?:\w+ ){0,2}(?:AUS|BE)LEGEN\b|AUSKLEIDEN|BEREIT(?:STELLEN|LEGEN)|VORBEREITEN|HERAUSNEHMEN|\bVOM BLECH"
        + @"|\bGREASE\b|\bLINE\b(?!.*\b(?:PASTRY|DOUGH)\b)|\b(?:BUTTER|OIL|FLOUR) (?:A|AN|THE|YOUR)\b|\bPREPARE\b|\bREMOVE\b|\bTAKE\b"
        + @"|\b(?:ENGRAS|UNT|FORR|ENHARIN|PREPAR|SAC|RETIR)(?:A|AR|E)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex OnlyReady();

    /// <summary>Food goes onto the tray that was only greased so far.</summary>
    [GeneratedRegex(@"\bDARAUF|\bDARIN|\bHINEIN|\b(?:ON|IN|INTO|ONTO) IT\b|\bENCIMA\b|\bDENTRO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex OnIt();

    [GeneratedRegex(@"(?<!\b(?:AUS|VON) DE[RM] (?:\w+ )?)\b(?:PFANNE|TOPF)|\bHERD\b|(?<!\bFROM (?:A|THE) (?:\w+ )?)\b(?:SKILLET|SAUCEPAN|FRYING PAN)|\bIN (?:A|THE) (?:\w+ )?(?:PAN|POT)\b|\bSTOVE|(?<!\bDE LA )\b(?:SARTEN|OLLA|CAZUELA|CAZO)", Options, RegexLimits.MatchMs)]
    private static partial Regex Stove();

    /// <summary>Verb forms only: no "cookies", "cooking spray", "papel de cocina" or "Braten" as a piece of meat.</summary>
    [GeneratedRegex(
        @"\bGAREN\b|\bGAR\b|(?<!\b(?:DEN|DER|DEM|DES|EINEN) )(?!(?<=^\s*)BRATEN (?:AUF|IN|AUS)\b)\bBRATEN\b|\bROESTEN\b|(?<!\bZUM )\bUEBERBACK(?:EN|T)\b|(?<!\bZUM )\bGRATINIER(?:EN|T)\b|(?<!\bZUM )\bSCHMOREN\b|\bGOLD(?:BRAUN|GELB)\b"
        + @"|\bCOOK\b|\b(?:KEEP|CONTINUE|FINISH|START) COOKING\b|\bCOOKED THROUGH\b|\bBRAISE\b|\bBROIL\b|\bGRILL\b|\bGRATINATE\b|\bUNTIL (?:\w+ ){0,3}(?:COOKED|GOLDEN|BROWN|BROWNED|BUBBLING)\b"
        + @"|(?<!\b(?:DE|LA) )\bCOCIN(?:A|AR|E|AL[OA]S?)\b|\bGRATIN(?:A|AR|E|AL[OA]S?)\b|\bASA(?:R|L[OA]S?)?\b|\bDORA(?:R|L[OA]S?)?\b|\bBRASEA(?:R|L[OA]S?)?\b|\bHASTA (?:\w+ ){0,4}(?:DOR|GRATIN)", Options, RegexLimits.MatchMs)]
    private static partial Regex Verb();

    /// <summary>Oven heat, from 50 degrees on: dough also rises at 30.</summary>
    [GeneratedRegex(@"\b(?:[5-9]\d|\d{3})\s*(?:(?:GRAD|DEGREES?|GRADOS|C|F)\b|[\u00b0\u00ba])|\bGAS (?:MARK )?\d", Options, RegexLimits.MatchMs)]
    private static partial Regex Temperature();

    [GeneratedRegex(
        @"(?<!\b(?:NACH|AFTER|TRAS)\s[\d\s-]*)\d[\s-]*(?:MIN(?:S|UTEN?|UTES?|UTOS?)?|STD|STUNDEN?|HOURS?|HRS?|H|HORAS?)\b|\bVIERTELSTUNDE|\bDREIVIERTELSTUNDE"
        + @"|\b(?:EINE|HALBE|HALBEN|ANDERTHALB|ZWEI|DREI) STUNDEN?\b|\b(?:AN|ONE|TWO|THREE) HOURS?\b|\b(?:UNA|MEDIA|DOS|TRES) HORAS?\b"
        + @"|\b(?:ZEHN|FUENFZEHN|ZWANZIG|DREISSIG|VIERZIG|TEN|FIFTEEN|TWENTY|THIRTY|FORTY|DIEZ|QUINCE|VEINTE|TREINTA|CUARENTA) MIN", Options, RegexLimits.MatchMs)]
    private static partial Regex Duration();

    /// <summary>What a duration can stand for besides cooking: waiting, resting, chilling, rising, soaking, drying.</summary>
    [GeneratedRegex(
        @"\bRUHEN|\bRASTEN|\b(?:AUF)?GEHEN\b|KUEHL|\bKALT|FRIER|TROCKNEN|EINWEICH|QUELLEN|\bZIEHEN|DURCHZIEHEN|MARINIER|\bSTEHEN|\bLIEGEN|\bFEST WERDEN|TAUEN|\bBEISEITE|WARMEN ORT|\bWARTEN"
        + @"|(?<!\b(?:THE|DER|DEN|DEM) )\bREST(?:ING)?\b|\bCHILL|REFRIGERAT|\bFRIDGE|\bFREEZ|\bCOOL|\bRIS(?:E|ING)\b|\bPROV(?:E|ING)\b|\bPROOF|\bSOAK|\bDRY|\bSTAND\b|\bSIT\b|\bSET\b|\bASIDE\b|\bLEAVE\b|\bFIRM|MARINAT|\bTHAW|\bDEFROST|WARM PLACE|\bWAIT\b"
        + @"|\bREPOS|\bREFRIGER|\bNEVERA|\bFRIGORIF|\bENFRI|\bCONGEL|\bLEV(?:AR|E)\b|\bFERMENT|\bREMOJ|\bSECAR|\bSEQUE|\bMACER|\bMARIN|\bESPERA", Options, RegexLimits.MatchMs)]
    private static partial Regex Rest();

    [GeneratedRegex(@"KNETEN|RUEHREN\b|SCHLAGEN|\bKNEAD|\bMIX|\bBEAT|\bWHISK|\bAMAS|\bBAT(?:E|IR)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Handwork();
}
