using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>What a step does, as the picture that stands for it (img/cook-scenes.svg).</summary>
public enum StepScene
{
    /// <summary>Nothing recognised: the step stays words only.</summary>
    None = 0,

    /// <summary>Board and knife.</summary>
    Cut = 1,

    /// <summary>Bowl and spoon.</summary>
    Mix = 2,

    /// <summary>Pan on the flame.</summary>
    Pan = 3,

    /// <summary>Pot on the flame.</summary>
    Pot = 4,

    /// <summary>In the oven, or getting it hot.</summary>
    Oven = 5,

    /// <summary>A baking dish or tray being filled or greased.</summary>
    Dish = 6,

    /// <summary>In the fridge.</summary>
    Cool = 7,

    /// <summary>On the plate.</summary>
    Serve = 8,
}

/// <summary>
/// Picks the picture of a screen of the cooking mode from its words (docs/features/cooking-mode.md).
/// Presentation only, like <see cref="StepWork"/>: free, deterministic matching on German, English and
/// Spanish wording. A step with nothing certain gets no picture, because a wrong one misleads at the stove.
/// </summary>
public static partial class StepScenes
{
    /// <summary>The scenes of a recipe's screens. What goes on cooking without naming its pan or pot stays in the one before.</summary>
    public static IReadOnlyList<StepScene> ForAll(IReadOnlyList<string> screens)
    {
        ArgumentNullException.ThrowIfNull(screens);
        var scenes = new List<StepScene>(screens.Count);
        var heat = default(StepHeat);
        foreach (var screen in screens)
        {
            var scene = Of(screen, heat);
            scenes.Add(scene);
            var folded = StepWork.Fold(screen);
            heat = heat.After(folded, scene, NamedVessel(folded) == scene, GermanBakes().IsMatch(folded), Boils().IsMatch(folded));
        }

        return scenes;
    }

    /// <summary>The scene of a screen's text.</summary>
    /// <param name="text">The step's words.</param>
    /// <param name="heat">The pan or pot of the screens before.</param>
    public static StepScene Of(string text, StepHeat heat = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        var onHeat = heat.Vessel;
        var folded = StepWork.Fold(text);
        // There is no picture of a waffle iron either, which gets hot and bakes as an oven does.
        if (WaffleIron().IsMatch(folded))
        {
            return StepScene.None;
        }

        var steams = Steams().IsMatch(folded);
        if (OvenItself().IsMatch(folded) || (!steams && OvenDishes.Read(folded).Cooks))
        {
            return StepScene.Oven;
        }

        // Where the food is matters more than the verb: "in einem Topf anbraten" is a pot, "in der Pfanne backen" a pan.
        if (NamedVessel(folded) is { } vessel)
        {
            return vessel;
        }

        if (steams)
        {
            return StepScene.Pot;
        }

        // There is no picture of a grill, and "braten" on it needs no pan.
        if (Grills().IsMatch(folded))
        {
            return StepScene.None;
        }

        var elsewhere = Bowl().IsMatch(folded) || Fills().IsMatch(folded);
        if (StepWork.NamesOven(text))
        {
            return Bakes(text, folded, heat with { Bakes = heat.Bakes && !elsewhere });
        }

        // Rice or pasta on the side cooks in a pot of its own, never in the pan of the step before.
        var beside = SideDish().IsMatch(folded) && !Joins().IsMatch(folded);
        var boils = Boils().IsMatch(folded);
        // Its own verb may need another vessel: nothing fries among boiling potatoes, and "Wasser mit restlichem Salz aufkochen" is no pan.
        // What is put to it only after frying ("Zwiebeln dünsten, Hackfleisch zugeben") was not fried in it.
        var (fries, joins) = (Fries().Match(folded), Joins().Match(folded));
        var changesVessel = (onHeat == StepScene.Pot && heat.Boils && fries.Success && !(joins.Success && joins.Index < fries.Index))
            || (onHeat == StepScene.Pan && boils && !joins.Success && CarriesRest().IsMatch(folded) && !Everything().IsMatch(folded));
        if (onHeat != StepScene.None && !elsewhere && !changesVessel && !(beside && onHeat != StepScene.Pot))
        {
            if (Stays().IsMatch(folded) && !boils && !PackageTime().IsMatch(folded))
            {
                return onHeat;
            }

            if (StepWork.TakesEverything(text) && !WorksCold(folded))
            {
                return onHeat;
            }
        }

        // Stirring everything together after cooking may happen in the pan or in a bowl.
        var mix = onHeat != StepScene.None && !elsewhere && Everything().IsMatch(folded) ? Match.Empty : StepWork.MixIn(folded);
        var simmers = Boils().Match(folded);
        var usual = First((fries, StepScene.Pan), (simmers, StepScene.Pot));
        return usual is { } verb && verb != onHeat && heat.Keeps(folded, verb, (verb == StepScene.Pan ? fries : simmers).Index)
            ? onHeat
            : usual
            ?? First(
                (Cools().Match(folded), StepScene.Cool), (Cuts().Match(folded), StepScene.Cut),
                (mix, StepScene.Mix), (Fills().Match(folded), StepScene.Dish), (Serves().Match(folded), StepScene.Serve))
            ?? StepScene.None;
    }

    /// <summary>The pan or pot a step names; null = none.</summary>
    private static StepScene? NamedVessel(string folded)
    {
        var pan = English().IsMatch(folded) ? EnglishPan().Match(folded) : Match.Empty;
        return First((Pan().Match(folded), StepScene.Pan), (pan, StepScene.Pan), (Pot().Match(folded), StepScene.Pot));
    }

    /// <summary>
    /// Where something bakes when no vessel is named: German calls both "backen", the cake in the oven and the pancake in
    /// the pan. <see cref="StepScene.None"/> when it may be either.
    /// </summary>
    private static StepScene Bakes(string text, string folded, StepHeat heat)
    {
        var onHeat = heat.Vessel;
        var clauses = Clause().Split(text).Select(StepWork.Fold).ToList();
        if (!GermanBakes().IsMatch(folded) || Fills().IsMatch(folded) || OnATray().IsMatch(folded)
            || clauses.Exists(clause => OvenHeat().IsMatch(clause) && !OtherHeat(clause)))
        {
            return StepScene.Oven;
        }

        var takesLong = TakesLong().IsMatch(folded);
        var turns = Turns().IsMatch(folded);
        // Fat for frying is in the pan, or in the pot that got it hot; not in one where something boils.
        var fries = onHeat == StepScene.Pot && !heat.Boils ? StepScene.Pot : StepScene.Pan;
        if ((!takesLong && (HotFat().IsMatch(folded) || clauses.Exists(clause => InFat().IsMatch(clause) && GermanBakes().IsMatch(clause))))
            || (PanFood().IsMatch(folded) && (turns || !takesLong)))
        {
            return fries;
        }

        if (Waffles().IsMatch(folded))
        {
            return StepScene.None;
        }

        if (heat.Bakes && onHeat == StepScene.Pan && !takesLong)
        {
            return StepScene.Pan;
        }

        // Nothing was on the stove, and it takes longer than a pan does.
        if (OvenFood().IsMatch(folded) || (takesLong && onHeat == StepScene.None))
        {
            return StepScene.Oven;
        }

        var goesOn = turns || (onHeat != StepScene.None && PointsBack().IsMatch(folded));
        return (goesOn, onHeat, takesLong) switch
        {
            (true, StepScene.None, _) or (true, _, true) => StepScene.None,
            (true, StepScene.Pot, _) when heat.Boils => StepScene.None,
            (true, _, _) => onHeat,
            (false, StepScene.Pan, false) => StepScene.None,
            _ => StepScene.Oven,
        };
    }

    /// <summary>Whether the step does something away from the stove, whatever it carries along ("die restlichen Auberginen").</summary>
    private static bool WorksCold(string folded) =>
        !Joins().IsMatch(folded)
        && (Cools().IsMatch(folded) || Cuts().IsMatch(folded) || Serves().IsMatch(folded) || Washes().IsMatch(folded)
            || StepWork.MixIn(folded) is { Success: true, Value: not ("WUERZEN" or "SEASON") });

    /// <summary>The oven's temperature as its display shows it ("180°"); null when the step names none, or more than one that could be meant.</summary>
    public static string? Temperature(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (DegreeRange().IsMatch(text))
        {
            return null;
        }

        var found = Clause().Split(text).Where(clause => !OtherHeat(StepWork.Fold(clause)))
            .SelectMany(clause => Degrees().Matches(clause)).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
        return found is [var only] ? only + "\u00b0" : null;
    }

    /// <summary>Whether the temperature at <paramref name="index"/> is the oven's: not the food's inside, nor a liquid's.</summary>
    internal static bool IsOvenHeat(string text, int index)
    {
        var start = 0;
        foreach (Match cut in Clause().Matches(text))
        {
            if (cut.Index >= index)
            {
                return !OtherHeat(StepWork.Fold(text[start..cut.Index]));
            }

            start = cut.Index + cut.Length;
        }

        return !OtherHeat(StepWork.Fold(text[start..]));
    }

    /// <summary>The inside of the food, or a liquid that is no matter of the oven.</summary>
    private static bool OtherHeat(string clause) =>
        CoreHeat().IsMatch(clause) || (Liquid().IsMatch(clause) && !StepWork.NamesOven(clause));

    private static StepScene? First(params (Match Match, StepScene Scene)[] found) =>
        found.Where(f => f.Match.Success).OrderBy(f => f.Match.Index).Select(f => (StepScene?)f.Scene).FirstOrDefault();

    /// <summary>The scene's name in the sprite.</summary>
    public static string Id(this StepScene scene) => scene switch
    {
        StepScene.Cut => "cut",
        StepScene.Mix => "mix",
        StepScene.Pan => "pan",
        StepScene.Pot => "pot",
        StepScene.Oven => "oven",
        StepScene.Dish => "dish",
        StepScene.Cool => "cool",
        StepScene.Serve => "serve",
        StepScene.None => "",
        _ => throw new ArgumentOutOfRangeException(nameof(scene), scene, null),
    };

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    /// <summary>Knife, peeler and grater; washing alone needs no board.</summary>
    [GeneratedRegex(@"SCHAEL(?!CHEN)|SCHNEID|\b(?:KLEIN|FEIN|GROB)?HACKEN\b|WUERFELN|ZERKLEINER|RASPELN|HOBELN|HALBIEREN|\bVIERTELN\b|ENTKERNEN|\bPEEL|\bCUT\b|\bCHOP|\bDICE\b|\bSLICE\b|\bMINCE\b|\bGRATE\b|\bHALVE\b|\bPELA|\bCORTA|\bPICA[RD]?\b|\bTROCEA|\bRALLA", Options, RegexLimits.MatchMs)]
    private static partial Regex Cuts();

    [GeneratedRegex(@"SCHUESSEL|\bSCHALEN?\b|\bTELLER|\bBOWL|\bBOL\b|\bCUENCO", Options, RegexLimits.MatchMs)]
    private static partial Regex Bowl();

    /// <summary>The heat is turned or the food left on it, without a word on where.</summary>
    [GeneratedRegex(@"\bHITZE\b|AUSBACKEN|AUSGEBACKEN|FRITTIER|\bGAREN\b|EINRUEHREN|\bGAR ZIEHEN|\bSTOCKEN|\bHEAT\b|\bSTIR IN\b|\bFUEGO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Stays();

    /// <summary>The oven by name, or what only an oven does. German "backen" alone may be a pan.</summary>
    [GeneratedRegex(@"OFEN(?!FEST|KARTOFFEL|GEMUESE|FRISCH)|\bOVEN|UEBERBACKEN|GRATINIER|\bBAKE\b|(?<!PAPEL DE )\bHORN(?:O|EA)", Options, RegexLimits.MatchMs)]
    private static partial Regex OvenItself();

    [GeneratedRegex(@"\b(?:GEBACKEN|BACK(?:EN?|T|ST))\b", Options, RegexLimits.MatchMs)]
    private static partial Regex GermanBakes();

    [GeneratedRegex(@"WAFFELEISEN|WAFFELAUTOMAT|\bWAFFLE (?:IRON|MAKER)|\bGOFRERA|\bWAFFLERA", Options, RegexLimits.MatchMs)]
    private static partial Regex WaffleIron();

    [GeneratedRegex(@"WAFFELN?\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Waffles();

    /// <summary>The tray in the plural and the paper on it, beside <see cref="Fills"/>.</summary>
    [GeneratedRegex(@"BLECHEN?\b|\bAUF (?:\w+ )?BACKPAPIER|FOERMCHEN|FORMEN\b(?= (?:FUELLEN|GEBEN|VERTEILEN))", Options, RegexLimits.MatchMs)]
    private static partial Regex OnATray();

    [GeneratedRegex(@"\d{2,3}\s*(?:\u00b0|\u00ba|GRAD\b)|UMLUFT|HEISSLUFT|(?:OBER|UNTER)HITZE", Options, RegexLimits.MatchMs)]
    private static partial Regex OvenHeat();

    /// <summary>A quarter of an hour or more, longer than anything stays on one side in a pan.</summary>
    [GeneratedRegex(@"\b(?:1[5-9]|[2-9]\d|\d{3})\s*MIN|\bSTUNDE|VIERTELSTUNDE", Options, RegexLimits.MatchMs)]
    private static partial Regex TakesLong();

    /// <summary>Baked from one side, then from the other.</summary>
    [GeneratedRegex(@"\bSEITEN?\b|\bWENDEN\b|\bGEWENDET\b|\bUMDREHEN\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Turns();

    /// <summary>What is baked goes into the pan of the step before, or bit by bit.</summary>
    [GeneratedRegex(@"\bDARIN\b|HINEIN|PORTIONSWEISE|PORTIONENWEISE|NACHEINANDER", Options, RegexLimits.MatchMs)]
    private static partial Regex PointsBack();

    [GeneratedRegex(@"\bI(?:NS?|M) (?:\w+ ){0,3}?\w*(?:BUTTER|OEL|FETT|SCHMALZ|MARGARINE)\b(?!-)", Options, RegexLimits.MatchMs)]
    private static partial Regex InFat();

    [GeneratedRegex(@"\bI(?:NS?|M) (?:\w+ )?HEISSE[MNRS]? \w*(?:BUTTER|OEL|FETT|SCHMALZ|MARGARINE)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex HotFat();

    /// <summary>What is baked in a pan and nowhere else.</summary>
    [GeneratedRegex(@"PFANNE?KUCHEN|EIERKUCHEN|PALATSCHINKEN?\b|OMELETT|\bCREPES?\b|PUFFERN?\b|REIBEKUCHEN|\bROESTI\b|PLAETZLI\b|\bBLINIS?\b|FLAEDL[IE]\b|\bPANCAKES?\b|SCHMARRE?N\b|BRATLINGE?N?\b|\bARME[NR]? RITTER|FOTZELSCHNITTEN", Options, RegexLimits.MatchMs)]
    private static partial Regex PanFood();

    [GeneratedRegex(@"\b\w*(?<!PFANN|PFANNE|EIER|REIBE)KUCHENS?\b|BROTE?\b|BROETCHEN|\bWECKEN\b|TORTEN?\b|TARTES?\b|QUICHES?\b|\bWAEHEN?\b|PIZZ(?:A|AS|EN)\b|KEKSE?N?\b|GUETZLI|PLAETZCHEN|COOKIES?\b|BISKUIT|MUFFINS?\b|STRUDEL|AUFLAUF|GRATIN|LASAGNE|BAGUETTE|BAISERS?\b|MERINGUE", Options, RegexLimits.MatchMs)]
    private static partial Regex OvenFood();

    [GeneratedRegex(@"\bDAMPF\b|DAEMPFEN\b|DAMPFGAR|\bSTEAM (?:FOR|THE|OVER|UNTIL)\b|\bSTEAMER\b|\bAL VAPOR\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Steams();

    [GeneratedRegex(@"\bGRILL(?:EN|S)?\b|\bBARBECUE|\bPARRILLA|\bBARBACOA", Options, RegexLimits.MatchMs)]
    private static partial Regex Grills();

    [GeneratedRegex(@"PFANNE|\bWOK\b|\bSKILLET|\bSARTEN", Options, RegexLimits.MatchMs)]
    private static partial Regex Pan();

    /// <summary>Not a tin for the oven ("cake pan").</summary>
    [GeneratedRegex(@"(?<!\b(?:CAKE|BAKING|ROASTING|LOAF|SHEET|SPRINGFORM|TART|PIE|MUFFIN) )\bPANS?\b", Options, RegexLimits.MatchMs)]
    private static partial Regex EnglishPan();

    /// <summary>English wording: "pan" is bread in Spanish.</summary>
    [GeneratedRegex(@"\b(?:THE|AND|IN|INTO|WITH|OVER|TO)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex English();

    /// <summary>What is cooked for itself and served with the rest.</summary>
    [GeneratedRegex(@"\b(?:\w*REIS|\w*NUDELN|PASTA|SPAGHETTI|COUSCOUS|BULGUR|QUINOA|RICE|NOODLES|ARROZ|FIDEOS)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex SideDish();

    /// <summary>Put to what is already cooking.</summary>
    [GeneratedRegex(@"\bDAZU(?:GEB|GIESS)|HINZU|ZUGEB|ZUGIESS|BEIGEB|BEIFUEG|EINRUEHR|UNTER(?:RUEHR|HEB|MISCH|MENG)|HINEIN|\bADD\b|\bSTIR IN\b|\bTOSS\b|\bANAD|\bAGREG|\bINCORPOR", Options, RegexLimits.MatchMs)]
    private static partial Regex Joins();

    [GeneratedRegex(@"PACKUNG|\bPACKAGE|\bPACKET|\bPAQUETE", Options, RegexLimits.MatchMs)]
    private static partial Regex PackageTime();

    [GeneratedRegex(@"\bWASCHEN\b|ABSPUELEN|\bWASH\b|\bRINSE\b|\bLAVA[RD]?\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Washes();

    [GeneratedRegex(@"\bRESTLICH|\bUEBRIGE|\bREMAINING|\bRESTANTE", Options, RegexLimits.MatchMs)]
    private static partial Regex CarriesRest();

    [GeneratedRegex(@"\bALLES\b|\bEVERYTHING\b|\bTODO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Everything();

    [GeneratedRegex(@"TOPF\b|TOEPFE|\bPOT\b|SAUCEPAN|\bOLLA|\bCAZUELA|\bCAZO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Pot();

    /// <summary>In a pan, also deep-frying ("ausbacken"), which is no baking.</summary>
    [GeneratedRegex(@"AUSBACKEN|AUSGEBACKEN|FRITTIER|BRATEN\b|\bBRAET|DUENSTEN|SCHWITZEN|ROESTEN|\bFRY\b|\bSAUT|\bSEAR\b|\bSOFR|\bSALTEA|\bDORA[RD]?\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Fries();

    [GeneratedRegex(@"\b(?:AUF|EIN|WEICH|GAR|VOR)?KOCHEN\b|KOECHELN|\bSIEDEN|BLANCHIER|SALZWASSER|\bBOIL|\bSIMMER|\bHERVIR|\bHIERV", Options, RegexLimits.MatchMs)]
    private static partial Regex Boils();

    [GeneratedRegex(@"(?<!\bAUS DEM )KUEHLSCHRANK|\b(?:KALT|KUEHL) ?STELLEN|(?<!\b(?:FROM|OUT OF) THE )\b(?:REFRIGERAT|FRIDGE)|\bCHILL\b|(?<!\bDE LA )\bNEVERA|(?<!\bDEL )\bREFRIGERA(?!T)", Options, RegexLimits.MatchMs)]
    private static partial Regex Cools();

    [GeneratedRegex(@"\b\w*(?:AUFLAUF|GRATIN|BACK|SPRING|KASTEN)FORM\b|\b(?:DIE|EINE|EINER|DER) (?:\w+ )?FORM\b|\b(?:BACK)?BLECH\b|\b(?:BAKING|ROASTING|CAKE|LOAF|SPRINGFORM|TART|PIE|MUFFIN) (?:SHEET|TRAY|DISH|TIN|PAN)\b|\bBANDEJA|\bMOLDE\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Fills();

    [GeneratedRegex(@"ANRICHTEN|(?<!\b(?:ZUM|VOR DEM|BIS ZUM) )\bSERVIEREN|GARNIEREN|\bSERVE\b|\bGARNISH|\bSERVIR|\bSIRV", Options, RegexLimits.MatchMs)]
    private static partial Regex Serves();

    [GeneratedRegex(@"(\d{2,3})\s*(?:\u00b0|\u00ba|Grad\b|degrees\b|grados\b)", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex Degrees();

    /// <summary>"180-200 °C": the display would show one of two.</summary>
    [GeneratedRegex(@"\d\s*(?:\u00b0|\u00ba)?\s*[CF]?\s*(?:-|\u2013|\b(?:bis|oder|to|or|a|o)\b)\s*\d{2,3}\s*(?:\u00b0|\u00ba|Grad\b|degrees\b|grados\b)", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex DegreeRange();

    [GeneratedRegex(@"[,.;:!?()]|\b(?:und|and|y|dann|then)\b", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex Clause();

    [GeneratedRegex(@"\bKERN|\bCORE\b|\bCENT(?:RE|ER)\b|\bINTERNAL|\bINTERNA\b|\bINTERIOR\b|\bINSIDE\b|\bINNEN|\bIM INNER|\bCENTRO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex CoreHeat();

    [GeneratedRegex(@"WASSER\b|MILCH\b|OEL\b|FETT\b|\bWATER\b|\bMILK\b|\bOIL\b|\bAGUA\b|\bLECHE\b|\bACEITE\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Liquid();
}
