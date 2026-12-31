using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>What kind of work a piece of a step is, for sharing the steps between two people.</summary>
public enum StepWorkKind
{
    /// <summary>Goes on with what is on the way: whatever is not clearly one of the others.</summary>
    Main = 0,

    /// <summary>Washing, peeling, cutting, mixing in a bowl: needs only its ingredients.</summary>
    Prep = 1,

    /// <summary>Something that cooks on its own beside the rest (pasta water, rice, potatoes).</summary>
    SidePot = 2,

    /// <summary>Only "preheat the oven" or "put the water on".</summary>
    Preheat = 3,
}

/// <summary>
/// Reads from the words of a stored step whether somebody else could do it at the same time
/// (docs/features/cooking-together.md). Presentation only, like <see cref="StepTimers"/>: deterministic
/// matching on German, English and Spanish wording. When unsure the answer is
/// <see cref="StepWorkKind.Main"/>, which keeps the recipe's order.
/// </summary>
public static partial class StepWork
{
    /// <summary>The kind of a screen's text; <paramref name="cold"/>: nothing but side pots of the recipe has been on the heat yet.</summary>
    public static StepWorkKind KindOf(string text, bool cold)
    {
        ArgumentNullException.ThrowIfNull(text);
        var sentences = StepSplitter.Sentences(text.Trim()).ConvertAll(Fold);
        var rest = string.Join(' ', sentences.FindAll(s => !IsPreheat(s)));
        if (rest.Length == 0)
        {
            return sentences.Count > 0 ? StepWorkKind.Preheat : StepWorkKind.Main;
        }

        if (GoesOn().IsMatch(rest) || PouredIn().IsMatch(rest))
        {
            return StepWorkKind.Main;
        }

        if (Heat().IsMatch(rest) || CooksInOven(rest))
        {
            return Water().IsMatch(rest) ? StepWorkKind.SidePot : StepWorkKind.Main;
        }

        // "Verrühren" may mean the pan as well once something is cooking, unless a bowl is named.
        return Cut().IsMatch(rest) || (Mix().IsMatch(rest) && (cold || Bowl().IsMatch(rest)))
            ? StepWorkKind.Prep
            : StepWorkKind.Main;
    }

    /// <summary>Only washes, peels or cuts: what it names is the whole food, and later steps mean the same one.</summary>
    internal static bool OnlyCuts(string text) =>
        KindOf(text, cold: true) == StepWorkKind.Prep && !Mix().IsMatch(Fold(text));

    /// <summary>Whether folded text cuts or washes without cooking or mixing anything, also "everything": it is all still there afterwards.</summary>
    internal static bool UsesNothingUp(string folded) =>
        Cut().IsMatch(folded) && !Heat().IsMatch(folded) && !Mix().IsMatch(folded) && !CooksInOven(folded);

    /// <summary>Where folded text stirs things together.</summary>
    internal static Match MixIn(string folded) => Mix().Match(folded);

    /// <summary>The author says it runs beside the step before ("In der Zwischenzeit ...", "Meanwhile, ...").</summary>
    internal static bool StartsMeanwhile(string text) => Meanwhile().IsMatch(Fold(text));

    /// <summary>Whether something is on the heat in it.</summary>
    internal static bool IsHot(string text) => Heat().IsMatch(Fold(text)) || CooksInOven(Fold(text));

    /// <summary>Takes up everything prepared so far without naming it ("alles", "das Gemüse", "the remaining ingredients").</summary>
    internal static bool TakesEverything(string text) => Everything().IsMatch(Fold(text));

    /// <summary>An ingredient line that is only water.</summary>
    internal static bool IsWater(string name) => Water().IsMatch(Fold(name));

    /// <summary>Names the oven, so it waits for the preheating.</summary>
    internal static bool NamesOven(string text) => Oven().IsMatch(Fold(text));

    private static bool CooksInOven(string folded) =>
        Oven().IsMatch(folded) || OvenDishes.Read(folded).Cooks;

    /// <summary>A sentence that only gets the oven or the water going, with no ingredient work in it.</summary>
    private static bool IsPreheat(string sentence) =>
        PreheatWord().IsMatch(sentence) && !Cut().IsMatch(sentence) && !Mix().IsMatch(sentence) && !GoesOn().IsMatch(sentence) && !PouredIn().IsMatch(sentence);

    /// <summary>Lower case with umlauts written out ("schälen" is not "Schale"), other accents dropped.</summary>
    internal static string Fold(string text)
    {
        var folded = new StringBuilder(text.Length + 8);
        foreach (var c in text.Normalize(NormalizationForm.FormC).ToUpperInvariant())
        {
            _ = c switch
            {
                '\u00c4' => folded.Append("AE"),
                '\u00d6' => folded.Append("OE"),
                '\u00dc' => folded.Append("UE"),
                '\u00df' => folded.Append("SS"),
                _ => folded.Append(c),
            };
        }

        var plain = new StringBuilder(folded.Length);
        foreach (var c in folded.ToString().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                _ = plain.Append(c);
            }
        }

        return plain.ToString();
    }

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    /// <summary>Knife, peeler and sink. "Hackfleisch" and "Wuerfel" as a thing are no action.</summary>
    [GeneratedRegex(
        @"\bWASCH|GEWASCHEN|\bABWASCH|ABSPUEL|ABBRAUS|SCHAEL|\bPUTZ|GEPUTZT|SCHNEID|GESCHNITTEN|\b(?:KLEIN|FEIN|GROB)?(?:GE)?HACK(?:EN|T)\b|WUERFELN|GEWUERFELT|ZERKLEIN|\bREIBEN\b|RASPEL|HOBEL|HALBIER|\bVIERTELN\b|GEVIERTELT|ENTKERN|ENTSTEIN|\bZUPF|ABZUPF|GEZUPFT|\bTUPF|TROCKENTUPF|AUSPRESS|\bPRESSEN\b"
        + @"|\bWASH|\bRINSE|\bPEEL|\bCUT\b|\bCHOP|\bDICE\b|\bSLIC|\bMINCE\b|\bGRATE\b|\bHALVE\b|\bQUARTER\b|\bTRIM\b|\bCRUSH|\bPAT\b|\bCORE\b|\bJUICE THE\b|\bZEST THE\b"
        + @"|\bLAVA|\bPELA|\bCORTA|\bPICA[RD]?\b|\bTROCEA|\bRALLA|\bEXPRIM", Options, RegexLimits.MatchMs)]
    private static partial Regex Cut();

    /// <summary>Stirring cold things together.</summary>
    [GeneratedRegex(@"VERRUEHR|VERMISCH|\bMISCHEN\b|VERMENG|VERQUIRL|\bKNETEN\b|VERKNETEN|AUFSCHLAGEN|\bMARINIER|\bWUERZEN\b|\bWHISK|\bMIX\b|\bCOMBINE|\bKNEAD|\bBEAT\b|\bMARINATE|\bSEASON\b|\bMEZCLA[RD]?\b|\bBATE|\bBATIR|\bAMASA|\bMARINA[RD]?\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Mix();

    [GeneratedRegex(@"SCHUESSEL|\bSCHALE\b|\bTELLER|\bBOWL|\bPLATES?\b|\bBOL\b|\bCUENCO|\bFUENTE\b|\bPLATO", Options, RegexLimits.MatchMs)]
    private static partial Regex Bowl();

    /// <summary>Anything on the stove or in the oven.</summary>
    [GeneratedRegex(
        @"HITZ|\bHEISS|ERWAERM|AUFWAERM|\bWARM|BRATEN|BRAET|KOCH(?!SCHINKEN|SAHNE)|KOECHEL|\bSIED|DUENST|SCHWITZ|ROEST|\bBACK(?!PULVER|PAPIER|BLECH|FORM|\b)|GEBACKEN|\bAUSBACK|OFEN(?!FEST)|\bTOPF|PFANNE|\bHERD|GRILL|SCHMELZ|GESCHMOLZEN|ZERLASS|SCHMOR|\bGAREN\b|\bGAR\b|BLANCHIER|ABGIESS|ABSCHRECK|ABLOESCH|QUELLEN|\bAUFSETZEN\b|KARAMELL|FRITTIER|DAEMPF|STOCKEN|REDUZIER"
        + @"|\bHEAT|\bHOT\b|\bWARM|\bFRY|\bFRIED|\bBOIL|\bSIMMER|\bBAK(?!ING (?:POWDER|SODA|PAPER|PARCHMENT|SHEET|TRAY|DISH|TIN))|\bOVEN|\bPANS?\b|\bPOTS?\b|\bSKILLET|\bWOK|SAUCEPAN|\bROAST|\bSAUT|\bBROWN\b|\bSEAR|\bTOAST|\bMELT|\bDRAIN|\bCOOK|\bSTEAM|\bSTOVE|\bREDUCE"
        + @"|\bCALIENT|\bCALENT|\bSARTEN|\bOLLA|\bCAZUELA|\bCAZO|\bHERV|\bHIERV|\bCOCE|\bCOCI|\bCUEC|\bFREI|\bFRIE|(?<!PAPEL DE )\bHORN|\bASA[RD]?\b|\bDORA|\bSOFR|\bESCURR|\bDERRET|\bFUEGO|\bSALTEA", Options, RegexLimits.MatchMs)]
    private static partial Regex Heat();

    /// <summary>Boils in water of its own.</summary>
    [GeneratedRegex(@"SALZWASSER|PACKUNGSA|\bWASSER\b|\bSALTED WATER|\bBOILING WATER|PACKAGE (?:INSTRUCTIONS|DIRECTIONS)|PACKET INSTRUCTIONS|\bAGUA\b|INSTRUCCIONES DEL PAQUETE", Options, RegexLimits.MatchMs)]
    private static partial Regex Water();

    /// <summary>Liquid for what is already cooking: water in it makes no pot of its own.</summary>
    [GeneratedRegex(@"ABLOESCH|ABGELOESCHT|(?:AN|AUF|ZU|EIN|UEBER|DAZU)(?:ZU)?(?:GIESS|GEGOSSEN)|AUF(?:ZU)?FUELL|AUFGEFUELLT|\bDEGLAZ|\bTOP UP\b|\bLOOSEN|\bSPLASH OF|\bDESGLAS|\bRIEG|\bMOJA", Options, RegexLimits.MatchMs)]
    private static partial Regex PouredIn();

    /// <summary>Joins what is already there, points back to it, or ends the dish.</summary>
    [GeneratedRegex(
        @"\bDAZU|HINZU|\bZUGE[BG]|\bBEIGE[BG]|\bBEIFUEG|UNTERRUEHR|UNTERHEB|UNTERZIEH|UNTERMISCH|UNTERMENG|EINRUEHR|EINLEGEN\b|\bDARUEBER|\bDARAUF|\bDARIN|\bDAMIT|\bDARUNTER|HINEIN|\bANRICHT|SERVIER|GARNIER|BESTREU|BETRAEUFEL|ABSCHMECK|\bALLES\b|\bUEBRIGE|\bRESTLICHE|\bVORBEREITETE|\bGEKOCHTE|\bGEBRATENE|\bIN (?:DIE|DER) (?:HEISSE )?(?:PFANNE|SAUCE|SOSSE|FORM|SUPPE)|\bIN DEN TOPF|\bIM TOPF"
        + @"|\b(?:DIE|DER|DEN|DEM|ZUR|ZUM) (?:\w+ )?\w*(?:MASSE|MISCHUNG|TEIG|SAUCE|SOSSE|FUELLUNG|MARINADE|SUPPE|CREME|BRUEHE|DRESSING)\b"
        + @"|\bADD\b|\bADDING|\bSTIR IN|\bFOLD|\bPOUR|\bRETURN|\bSERVE|\bGARNISH|\bSPRINKLE|\bDRIZZLE|\bTOSS|\bEVERYTHING|\bREMAINING|\bTOP WITH|\bTHE (?:\w+ )?(?:MIXTURE|DOUGH|BATTER|SAUCE|FILLING|MARINADE|SOUP|PAN|POT|SKILLET|DRESSING)\b"
        + @"|\bANAD|\bAGREG|\bINCORPOR|\bVIERTE\b|\bVIERTA\b|\bVERTER\b|\bSIRV|\bSERVIR|\bESPOLVORE|\bTODO\b|\bRESTANTE|\bRESTO\b|\bLA (?:MEZCLA|MASA|SALSA|SARTEN|OLLA|SOPA)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex GoesOn();

    [GeneratedRegex(@"VORHEIZ|\bPREHEAT|\bPRECALIENT|WASSER (?:\w+ ){0,5}(?:AUFKOCHEN|KOCHEN BRINGEN|SIEDEN BRINGEN|AUFSETZEN)\W*$|\bBRING (?:\w+ ){0,6}WATER TO (?:A|THE) BOIL\W*$|\bPON(?:ER)? (?:\w+ ){0,4}AGUA A HERVIR\W*$", Options, RegexLimits.MatchMs)]
    private static partial Regex PreheatWord();

    [GeneratedRegex(@"^\W*(?:IN DER ZWISCHENZEIT|INZWISCHEN|WAEHRENDDESSEN|WAEHREND|UNTERDESSEN|DERWEIL|PARALLEL|GLEICHZEITIG|MEANWHILE|IN THE MEANTIME|WHILE\b|AT THE SAME TIME|MIENTRAS|ENTRETANTO|AL MISMO TIEMPO)", Options, RegexLimits.MatchMs)]
    private static partial Regex Meanwhile();

    [GeneratedRegex(@"\bALLES\b|\bALLE \w*ZUTATEN|\b\w*GEMUESE\b|\bZUTATEN\b|\bRESTLICHE|\bUEBRIGE|\bVORBEREITETE|\bEVERYTHING|\bVEGETABLES|\bINGREDIENTS|\bREMAINING|\bTODO|\bVERDURAS|\bINGREDIENTES|\bRESTANTE", Options, RegexLimits.MatchMs)]
    private static partial Regex Everything();

    [GeneratedRegex(@"OFEN(?!FEST|KARTOFFEL|GEMUESE|FRISCH)|\bBACK(?!PULVER|PAPIER|BLECH|FORM|\b)|\bOVEN|\bBAK(?!ING (?:POWDER|SODA|PAPER|PARCHMENT|SHEET|TRAY|DISH|TIN))|\bROAST|(?<!PAPEL DE )\bHORN", Options, RegexLimits.MatchMs)]
    private static partial Regex Oven();
}
