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
    /// <summary>The scenes of a recipe's screens. What goes on cooking without naming its pan stays in the one before.</summary>
    public static IReadOnlyList<StepScene> ForAll(IReadOnlyList<string> screens)
    {
        ArgumentNullException.ThrowIfNull(screens);
        var scenes = new List<StepScene>(screens.Count);
        var onHeat = StepScene.None;
        foreach (var screen in screens)
        {
            var scene = Of(screen, onHeat);
            scenes.Add(scene);
            onHeat = scene switch
            {
                StepScene.Pan or StepScene.Pot => scene,
                StepScene.Oven or StepScene.Cool or StepScene.Serve or StepScene.Dish => StepScene.None,
                StepScene.None or StepScene.Cut or StepScene.Mix => onHeat,
                _ => onHeat,
            };
        }

        return scenes;
    }

    /// <summary>The scene of a screen's text.</summary>
    /// <param name="text">The step's words.</param>
    /// <param name="onHeat">The pan or pot of the screens before; none = nothing is cooking.</param>
    public static StepScene Of(string text, StepScene onHeat = StepScene.None)
    {
        ArgumentNullException.ThrowIfNull(text);
        var folded = StepWork.Fold(text);
        if (StepWork.NamesOven(text) || OvenDishes.Read(folded).Cooks || Bakes().IsMatch(folded))
        {
            return StepScene.Oven;
        }

        // Where the food is matters more than the verb: "in einem Topf anbraten" is a pot.
        if (First((Pan().Match(folded), StepScene.Pan), (Pot().Match(folded), StepScene.Pot)) is { } vessel)
        {
            return vessel;
        }

        var staysOnHeat = onHeat != StepScene.None && !Bowl().IsMatch(folded)
            && (StepWork.TakesEverything(text) || (Stays().IsMatch(folded) && !Boils().IsMatch(folded)));
        return staysOnHeat
            ? onHeat
            : First((Fries().Match(folded), StepScene.Pan), (Boils().Match(folded), StepScene.Pot))
                ?? First(
                    (Cools().Match(folded), StepScene.Cool), (Cuts().Match(folded), StepScene.Cut),
                    (StepWork.MixIn(folded), StepScene.Mix), (Fills().Match(folded), StepScene.Dish), (Serves().Match(folded), StepScene.Serve))
                ?? StepScene.None;
    }

    /// <summary>The oven's temperature as its display shows it ("180°"); null when the step names none.</summary>
    public static string? Temperature(string text) =>
        Degrees().Match(text) is { Success: true } match ? match.Groups[1].Value + "\u00b0" : null;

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

    [GeneratedRegex(@"SCHUESSEL|\bBOWL|\bBOL\b|\bCUENCO", Options, RegexLimits.MatchMs)]
    private static partial Regex Bowl();

    /// <summary>The heat is turned or the food left on it, without a word on where.</summary>
    [GeneratedRegex(@"\bHITZE\b|AUSBACKEN|AUSGEBACKEN|FRITTIER|\bGAREN\b|EINRUEHREN|\bGAR ZIEHEN|\bSTOCKEN|\bHEAT\b|\bSTIR IN\b|\bFUEGO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Stays();

    [GeneratedRegex(@"\b(?:UEBER)?BACKEN\b|GRATINIER|\bBAKE\b|\bHORNEA", Options, RegexLimits.MatchMs)]
    private static partial Regex Bakes();

    [GeneratedRegex(@"PFANNE|\bWOK\b|\bPAN\b|\bSKILLET|\bSARTEN", Options, RegexLimits.MatchMs)]
    private static partial Regex Pan();

    [GeneratedRegex(@"TOPF\b|TOEPFE|\bPOT\b|SAUCEPAN|\bOLLA|\bCAZUELA|\bCAZO\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Pot();

    /// <summary>In a pan, also deep-frying ("ausbacken"), which is no baking.</summary>
    [GeneratedRegex(@"AUSBACKEN|AUSGEBACKEN|FRITTIER|BRATEN\b|\bBRAET|DUENSTEN|SCHWITZEN|ROESTEN|\bFRY\b|\bSAUT|\bSEAR\b|\bSOFR|\bSALTEA|\bDORA[RD]?\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Fries();

    [GeneratedRegex(@"\b(?:AUF|EIN|WEICH|GAR|VOR)?KOCHEN\b|KOECHELN|\bSIEDEN|BLANCHIER|SALZWASSER|\bBOIL|\bSIMMER|\bHERVIR|\bHIERV", Options, RegexLimits.MatchMs)]
    private static partial Regex Boils();

    [GeneratedRegex(@"KUEHLSCHRANK|\b(?:KALT|KUEHL) ?STELLEN|\bREFRIGERAT|\bFRIDGE|\bCHILL\b|\bNEVERA|\bREFRIGER", Options, RegexLimits.MatchMs)]
    private static partial Regex Cools();

    [GeneratedRegex(@"\b\w*(?:AUFLAUF|GRATIN|BACK|SPRING|KASTEN)FORM\b|\b(?:DIE|EINE|EINER|DER) (?:\w+ )?FORM\b|\b(?:BACK)?BLECH\b|\bBAKING (?:SHEET|TRAY|DISH|TIN)\b|\bBANDEJA|\bMOLDE\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Fills();

    [GeneratedRegex(@"ANRICHTEN|SERVIEREN|GARNIEREN|\bSERVE\b|\bGARNISH|\bSERVIR|\bSIRV", Options, RegexLimits.MatchMs)]
    private static partial Regex Serves();

    [GeneratedRegex(@"(\d{2,3})\s*(?:\u00b0|\u00ba|Grad\b|degrees\b|grados\b)", RegexOptions.IgnoreCase | Options, RegexLimits.MatchMs)]
    private static partial Regex Degrees();
}
