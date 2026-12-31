using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>What the screens before left on the stove, for the picture of a step that names no vessel (<see cref="StepScenes"/>).</summary>
/// <param name="Vessel">The pan or pot; <see cref="StepScene.None"/> = nothing is cooking.</param>
/// <param name="Named">Whether a step named it. One only guessed from a verb gives way to the next verb.</param>
/// <param name="Bakes">Whether that pan is what the recipe bakes in ("in der Pfanne backen", pancakes).</param>
/// <param name="Boils">Whether a liquid is in that pot: nothing is fried in it then.</param>
public readonly partial record struct StepHeat(StepScene Vessel, bool Named = false, bool Bakes = false, bool Boils = false)
{
    /// <summary>The stove after a screen that shows <paramref name="scene"/>.</summary>
    internal StepHeat After(string folded, StepScene scene, bool named, bool bakes, bool boils)
    {
        var before = Vessel == scene && !(scene == StepScene.Pot && named && AnotherPot().IsMatch(folded)) ? this : default;
        return scene switch
        {
            StepScene.Pan => new(scene, named || before.Named, Bakes: before.Bakes || bakes),
            StepScene.Pot => new(scene, named || before.Named, Boils: before.Boils || boils || Liquid().IsMatch(folded)),
            StepScene.Oven or StepScene.Cool or StepScene.Serve or StepScene.Dish => default,
            StepScene.None or StepScene.Cut or StepScene.Mix => this,
            _ => this,
        };
    }

    /// <summary>
    /// Whether a verb that is usually done in the other vessel happens in the named one all the same: the onions of a
    /// stew fry in its pot, the tomatoes of a sauce simmer in its pan.
    /// </summary>
    /// <param name="folded">The step's words.</param>
    /// <param name="verb">The vessel its verb stands for.</param>
    /// <param name="at">Where that verb is.</param>
    internal bool Keeps(string folded, StepScene verb, int at)
    {
        if (!Named || (verb == StepScene.Pot && OwnWater().IsMatch(folded)))
        {
            return false;
        }

        // Put in first, then cooked. The other way round ("Speck braten und zugeben") it was cooked for itself.
        var together = Together().Match(folded);
        var goesOn = verb == StepScene.Pan ? !Boils : GoesOn().IsMatch(folded) && !SideDish().IsMatch(folded);
        return (together.Success && together.Index <= at) || (goesOn && !Beside().IsMatch(folded));
    }

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\b(?:EINEN|EINEM|ANDERE[NM]|ZWEITE[NM]|SEPARATE[NM]|AN?|ANOTHER|SECOND|SEPARATE|UNA?|OTR[AO]) (?:\w+ ){0,3}?(?:\w*TOPF|POT|SAUCEPAN|OLLA|CAZUELA|CAZO)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex AnotherPot();

    [GeneratedRegex(@"WASSER\b|MILCH\b|BRUEHE|BOUILLON|\bFOND\b|SUPPE\b|\bGAREN\b|QUELLEN|\bWATER\b|\bMILK\b|\bBROTH\b|\bSTOCK\b|\bSOUP\b|\bAGUA\b|\bLECHE\b|\bCALDO\b|\bSOPA\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Liquid();

    /// <summary>Joins what is in the vessel, or points back to it.</summary>
    [GeneratedRegex(@"\bDAZU(?:GEB|GIESS)|HINZU|ZUGEB|ZUGIESS|BEIGEB|BEIFUEG|EINRUEHR|UNTER(?:RUEHR|HEB|MISCH|MENG)|HINEIN|\bDARIN\b|ABLOESCH|ANGIESS|AUFGIESS|AUFFUELL|\bMIT(?:BRATEN|ROESTEN|DUENSTEN|ANBRATEN)|\bADD\b|\bSTIR IN\b|\bPOUR IN\b|\bDEGLAZ|\bIN IT\b|\bANAD|\bAGREG|\bINCORPOR|\bVIERTE\b|\bVERTER\b", Options, RegexLimits.MatchMs)]
    private static partial Regex Together();

    /// <summary>The author says it runs beside what is cooking.</summary>
    [GeneratedRegex(@"ZWISCHENZEIT|INZWISCHEN|WAEHRENDDESSEN|UNTERDESSEN|DERWEIL|\bPARALLEL|GLEICHZEITIG|NEBENBEI|\bSEPARAT|MEANWHILE|IN THE MEANTIME|\bMIENTRAS|\bENTRETANTO", Options, RegexLimits.MatchMs)]
    private static partial Regex Beside();

    /// <summary>Boils in water of its own; water that is poured to the rest is none.</summary>
    [GeneratedRegex(@"SALZWASSER|\bIN (?:\w+ ){0,3}?(?:WASSER|WATER)\b|WASSER (?:(?!UND\b|ZU|DAZU|HINZU|BEI|EIN|AN|AUF)\w+ ){0,5}?(?:AUFKOCHEN|(?:ZUM )?KOCHEN)\b|\bBOIL (?:\w+ ){0,2}WATER\b|\bWATER TO (?:A|THE) BOIL|\bHERVIR (?:\w+ ){0,2}AGUA\b|\bAGUA A HERVIR|\bEN AGUA\b|PACKUNG|\bPACKAGE|\bPACKET|\bPAQUETE", Options, RegexLimits.MatchMs)]
    private static partial Regex OwnWater();

    /// <summary>Only goes on ("20 Minuten köcheln lassen", "die Sauce aufkochen"), with no food that would need a pot of its own.</summary>
    [GeneratedRegex(@"KOECHEL|EINKOCHEN|\bSIMMER|\bFUEGO (?:LENTO|BAJO)|(?<!\bFUER DIE )(?<!\bFUER EINE )\b\w*(?:SAUCE|SOSSE)\b|^\W*(?:(?:ZUGEDECKT|OFFEN|OHNE|DECKEL|DANN|DANACH|KURZ|NOCH(?:MALS?)?|EINMAL|WEITERE|ETWA|CA|RUND|BIS|ZU|UNTER|RUEHREN|BEI|\w+ HITZE|\d+|MIN|MINUTEN?|STUNDEN?)\W+)*(?:AUF)?KOCHEN\b|^\W*(?:THEN |BRING (?:IT )?TO (?:A |THE )?)?BOIL (?:FOR|UNTIL|AND|\d)", Options, RegexLimits.MatchMs)]
    private static partial Regex GoesOn();

    /// <summary>Cooks for itself unless it is put to the rest.</summary>
    [GeneratedRegex(@"\b(?:\w*REIS|\w*NUDELN|PASTA|SPAGHETTI|COUSCOUS|BULGUR|QUINOA|\w*KARTOFFELN?|EIER|LINSEN|POLENTA|RICE|NOODLES|POTATOES|EGGS|LENTILS|ARROZ|FIDEOS|PATATAS|HUEVOS|LENTEJAS)\b", Options, RegexLimits.MatchMs)]
    private static partial Regex SideDish();
}
