using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// The pack or state written behind a food without a comma: "Kichererbsen aus dem Glas",
/// "Pilze getrocknet". The last word is then no food, so the name is turned into the form the
/// lists are read by ("kichererbsen", "getrocknete pilze").
/// </summary>
public static partial class FoodInMedium
{
    /// <summary>
    /// States whose food is rated by its own entry, also in front ("geröstete Mandeln"). Not
    /// listed, because they make another food of it: "eingelegt", "mariniert", "geräuchert",
    /// "fermentiert". Such a line keeps its gap.
    /// </summary>
    private const string SameFood =
        "tiefgekühlt|tiefgefroren|gefroren|frisch|getrocknet|roh|gekocht|vorgekocht|gegart|vorgegart|gesotten|gedämpft|gedünstet"
        + "|blanchiert|geröstet|gebraten|gebacken|passiert|püriert|gemahlen|gesalzen|ungesalzen|ungeschält";

    private const string HowDone = "hart|weich|fein|grob|frisch|leicht|gut|kurz|ganz|sehr|schonend|selbst";

    /// <summary>Not "gehackt": minced meat has an entry of its own.</summary>
    private const string Cut = "geschält|gepellt|halbiert|geviertelt|gewürfelt|geschnitten|gerieben|zerdrückt|abgetropft";

    private const string PickledGherkin = "essiggurke";

    /// <summary>
    /// What may stand between "aus" and the pack ("aus einer großen Dose", "vom Glas"). Every pattern
    /// that reads a pack takes it from here, so that none drops a pack another one had to see.
    /// </summary>
    internal const string OfThePack = @"(?:\s+(?:der|dem|den|einer|einem))?(?:\s+\d+)?(?:\s+\S+e[nmr])?\s+";

    private const string PackBehind = $@"\s+(?:im|in|aus|von|vom){OfThePack}(?:{Pack})";

    /// <summary>
    /// Vegetables that lie in vinegar when they come from a jar, so the fresh food's entry would be
    /// too mild. Gherkins have an entry of their own, the others keep a gap; red cabbage is cooked
    /// with vinegar in a can too. No "mit" in front, where another food would get lost.
    /// </summary>
    [GeneratedRegex($@"^(?:(?!(?:mit|ohne)\s)\S+\s+)*\S*(?:(?<gherkin>(?<can>gurken?))|(?<can>rotkohl|rotkraut|rotkabis|blaukraut)|artischocken?(?:herz(?:en)?|böden)?|peperoni|peperoncini|pepperoni|pfefferoni|pfefferonen|paprika|paprikaschoten?|jalape[nñ]os?"
        + $@"|wei(?:ss|ß)(?:kohl|kraut|kabis)|blumenkohl|kohlrabi|radieschen|rettiche?|daikon|ingwer|knoblauch(?:zehen?)?|chilis?|chilischoten?|zwiebeln?|zwiebelchen|rande|randen|bete|beete|sellerie|kürbis|maiskölbchen|maiskolben)(?:\s+(?:{HowDone}|{SameFood}|{Cut}))*"
        + $@"\s+(?:im|in|aus|von|vom){OfThePack}(?:\S*(?:glas|gläsern)|(?(can)\S*(?:dosen?|büchsen?)|(?!)))$", RegexOptions.CultureInvariant)]
    private static partial Regex SoldPickled();

    /// <summary>A word in front that makes another food of it: "marinierte Pilze tk" are not rated like "tk Pilze".</summary>
    [GeneratedRegex(@"(?:^|\s)\S*(?:eingelegt|mariniert|geräuchert|fermentiert|gepökelt|gebeizt)(?:e[nmrs]?)?\s", RegexOptions.CultureInvariant)]
    private static partial Regex AnotherFoodInFront();

    /// <summary>What was done to a meat, written behind what it lies in ("in Öl mariniert"). "Gesalzen" is seasoning there.</summary>
    [GeneratedRegex(@"\s(?:luft)?(?:getrocknet|gedörrt|geräuchert|mariniert|eingelegt|gepökelt|gehackt|gemahlen)(?=\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex KeptBehind();

    [GeneratedRegex($@"^(?<food>.*?\p{{L}}.*?)(?:\s+(?:(?:{HowDone})\s+)*(?<state>{SameFood}|tk))+$", RegexOptions.CultureInvariant)]
    private static partial Regex StatesBehind();

    /// <summary>
    /// Only states may follow: in "Salami gebraten und frisch gehackte Petersilie" a second food does.
    /// </summary>
    [GeneratedRegex($@"(?<=\s(?:{SameFood}))\s+(?:und|&)\s+(?=(?:(?:{HowDone})\s+)*(?:{SameFood})(?:\s+(?:{HowDone}|{SameFood}|tk|{Cut}))*(?:{PackBehind})?(?:$|\s+(?:und|&|oder|in|im)\s))",
        RegexOptions.CultureInvariant)]
    private static partial Regex JoinedStates();

    /// <summary>How a food in such a state is cut behind an "und".</summary>
    [GeneratedRegex($@"(?<=\s(?:{SameFood}))\s+(?:und|&)\s+(?:in\s+(?:\w+\s+){{1,2}}geschnitten|(?:(?:{HowDone}|klein)\s+)*(?:{Cut}))$", RegexOptions.CultureInvariant)]
    private static partial Regex JoinedCut();

    /// <summary>
    /// "Cashewkerne geröstet und gesalzen" is one food in two states, no joined line, and "Eier
    /// gekocht und geschält" are cooked eggs.
    /// </summary>
    public static string WithoutJoinedStates(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return JoinedStates().Replace(JoinedCut().Replace(canonicalName, string.Empty), " ");
    }

    /// <summary>
    /// The name with every state in front and without its pack; unchanged when it names neither.
    /// "Tomaten mit Basilikum aus der Dose" stays whole: without the pack only the basil would be rated.
    /// Salt behind the name is seasoning and drops out; in front ("gesalzenes Rindfleisch") it cures.
    /// </summary>
    private static string StateInFront(string name)
    {
        var food = OutOfPack().Replace(name.Trim(), string.Empty);
        if (AnotherFoodInFront().IsMatch(food) || SecondFood().IsMatch(food))
        {
            return name.Trim();
        }

        var line = StatesBehind().Match(food);
        return line.Success && !IsHowDone(line.Groups["food"].Value)
            ? string.Join(' ', line.Groups["state"].Captures.Select(s => s.Value).Where(s => s != "gesalzen")
                .Select(s => s == "tk" ? s : $"{s}e").Append(line.Groups["food"].Value))
            : food;
    }

    [GeneratedRegex(@"\s(?:mit|ohne)\s", RegexOptions.CultureInvariant)]
    private static partial Regex SecondFood();

    /// <summary>The food in front of a pack or state, or empty when the name has neither.</summary>
    private static string BareFood(string name)
    {
        var food = OutOfPack().Replace(name, string.Empty);
        var bare = StatesBehind().Match(food) is { Success: true } line && !IsHowDone(line.Groups["food"].Value)
            ? line.Groups["food"].Value
            : food;
        return bare == name ? string.Empty : bare;
    }

    /// <summary>The food with what is said of it behind the medium: "rindfleisch in öl mariniert" → "rindfleisch mariniert".</summary>
    internal static string WithStateBehindMedium(string canonicalName, string food) =>
        MediumOf(canonicalName) is { } medium
            ? food + string.Concat(KeptBehind().Matches(medium).Select(m => m.Value)) + PackBehindMedium(medium)
            : food;

    /// <summary>
    /// "gurken aus dem glas" → "essiggurke"; another vegetable that is sold pickled keeps its jar and
    /// so its gap. Null for any other food, whose pack says nothing.
    /// </summary>
    private static string? FromPickleJar(string name) => SoldPickled().Match(name) switch
    {
        { Success: false } => null,
        var jar when jar.Groups["gherkin"].Success => PickledGherkin,
        _ => name,
    };

    /// <summary>
    /// The pack that is the medium itself or stands behind a cut or a plain liquid, and so belongs to
    /// the food, always as " aus dose". In "Poulet in Kokosmilch aus der Dose" only the milk is canned.
    /// </summary>
    private static string PackBehindMedium(string medium)
    {
        var name = TrailingPreparation().Replace(LeftOut().Replace(medium, string.Empty), string.Empty);
        if (InMedium().Match(name) is { Success: true } line)
        {
            return SaysNoFood(line.Groups["food"].Value) ? PackBehindMedium(line.Groups["medium"].Value) : string.Empty;
        }

        var last = name.Split(' ')[^1];
        return PackWord().IsMatch(last) && SaysNoFood(OutOfPack().Replace(name, string.Empty)) ? $" aus {last}" : string.Empty;
    }

    private static bool SaysNoFood(string part) => WithoutPack(part).Length == 0 || IsPlainLiquid(part);

    private static string? MediumOf(string canonicalName) =>
        InMedium().Match(canonicalName.Trim()) is { Success: true } line && !DescribesNextFood(line.Groups["medium"].Value)
            ? line.Groups["medium"].Value
            : null;

    /// <summary>True for "rindfleisch in rotwein", whose foods are rated one by one.</summary>
    internal static bool NamesMedium(string name) => MediumOf(name) is not null;

    /// <summary>The name without the states, cuts and pack that end it.</summary>
    internal static string WithoutTrailing(string name)
    {
        for (var before = string.Empty; before != name;)
        {
            before = name;
            name = OutOfPack().Replace(TrailingStates().Replace(name, string.Empty), string.Empty);
        }

        return name;
    }

    [GeneratedRegex($@"(?:\s+(?:{HowDone}|klein|{SameFood}|tk|{Cut}))+$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingStates();

    /// <summary>"Frisch gekocht" names no food.</summary>
    private static bool IsHowDone(string food) => HowDone.Split('|').Contains(food, StringComparer.Ordinal);

    private static bool IsOnlyPack(string alternative) => OutOfPack().Replace($" {alternative}", string.Empty).Length == 0;
}
