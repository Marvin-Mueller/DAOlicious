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
    /// Vegetables that lie in vinegar when they come from a jar, so the fresh food's entry would be
    /// too mild. Gherkins have an entry of their own, the others keep a gap.
    /// </summary>
    [GeneratedRegex($@"(?:^|\s)\S*(?:(?<gherkin>gurken?)|artischocken?(?:herz(?:en)?|böden)?|peperoni|peperoncini|pepperoni|pfefferoni|pfefferonen|paprika|paprikaschoten?|jalape[nñ]os?"
        + $@"|zwiebeln?|zwiebelchen|rande|randen|bete|beete|sellerie|kürbis|maiskölbchen|maiskolben)(?:\s+(?:{HowDone}|{SameFood}|{Cut}))*"
        + @"\s+(?:im|in\s+(?:der|einer|einem|dem)|aus(?:\s+(?:der|dem|einer|einem))?)\s+(?:\S*(?:glas|gläsern)|(?(gherkin)\S*(?:dosen?|büchsen?)|(?!)))$", RegexOptions.CultureInvariant)]
    private static partial Regex SoldPickled();

    /// <summary>A word in front that makes another food of it: "marinierte Pilze tk" are not rated like "tk Pilze".</summary>
    [GeneratedRegex(@"(?:^|\s)\S*(?:eingelegt|mariniert|geräuchert|fermentiert|gepökelt|gebeizt)(?:e[nmrs]?)?\s", RegexOptions.CultureInvariant)]
    private static partial Regex AnotherFoodInFront();

    /// <summary>What was done to a meat, written behind what it lies in ("in Öl mariniert").</summary>
    [GeneratedRegex(@"\s(?:luft)?(?:getrocknet|gedörrt|geräuchert|mariniert|eingelegt|gepökelt|gesalzen|gehackt|gemahlen)(?=\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex KeptBehind();

    [GeneratedRegex($@"^(?<food>.*?\p{{L}}.*?)(?:\s+(?:(?:{HowDone})\s+)*(?<state>{SameFood}|tk))+$", RegexOptions.CultureInvariant)]
    private static partial Regex StatesBehind();

    [GeneratedRegex($@"(?<=\s(?:{SameFood}))\s+(?:und|&)\s+(?=(?:(?:{HowDone})\s+)*(?:{SameFood})(?:\s|$))", RegexOptions.CultureInvariant)]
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

    /// <summary>The name with every state in front and without its pack; unchanged when it names neither.</summary>
    private static string StateInFront(string name)
    {
        var food = OutOfPack().Replace(name.Trim(), string.Empty);
        if (AnotherFoodInFront().IsMatch(food))
        {
            return name.Trim();
        }

        var line = StatesBehind().Match(food);
        return line.Success && !IsHowDone(line.Groups["food"].Value)
            ? string.Join(' ', line.Groups["state"].Captures.Select(s => s.Value == "tk" ? "tk" : $"{s.Value}e").Append(line.Groups["food"].Value))
            : food;
    }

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
    /// "gurken in lake aus dem glas" → "gurken aus dem glas" for a food that is sold pickled; for
    /// any other the pack says nothing and the food stays as it is.
    /// </summary>
    internal static string WithPickledPack(string canonicalName, string food) =>
        MediumOf(canonicalName) is { } medium && food + PackBehindMedium(medium) is var packed && SoldPickled().IsMatch(packed)
            ? packed
            : food;

    /// <summary>
    /// The pack that stands behind a cut or a plain liquid and so belongs to the food. In "Poulet
    /// in Kokosmilch aus der Dose" only the milk is canned.
    /// </summary>
    private static string PackBehindMedium(string medium) =>
        OutOfPack().Match(TrailingPreparation().Replace(medium, string.Empty)) is { Success: true } pack
            && medium[..pack.Index] is var bare
            && (WithoutPack(bare).Length == 0 || IsPlainLiquid(bare))
                ? pack.Value
                : string.Empty;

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
