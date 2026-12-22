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

    [GeneratedRegex($@"^(?<food>.*?\p{{L}}.*?)(?:\s+(?:(?:{HowDone})\s+)*(?<state>{SameFood}|tk))+$", RegexOptions.CultureInvariant)]
    private static partial Regex StatesBehind();

    [GeneratedRegex($@"(?<=\s(?:{SameFood}))\s+(?:und|&)\s+(?=(?:(?:{HowDone})\s+)*(?:{SameFood})(?:\s|$))", RegexOptions.CultureInvariant)]
    private static partial Regex JoinedStates();

    /// <summary>"Cashewkerne geröstet und gesalzen" is one food in two states, no joined line.</summary>
    public static string WithoutJoinedStates(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return JoinedStates().Replace(canonicalName, " ");
    }

    /// <summary>The name with every state in front and without its pack; unchanged when it names neither.</summary>
    private static string StateInFront(string name)
    {
        var food = OutOfPack().Replace(name.Trim(), string.Empty);
        return StatesBehind().Match(food) is { Success: true } line
            ? string.Join(' ', line.Groups["state"].Captures.Select(s => s.Value == "tk" ? "tk" : $"{s.Value}e").Append(line.Groups["food"].Value))
            : food;
    }

    /// <summary>The food in front of a pack or state, or empty when the name has neither.</summary>
    private static string BareFood(string name)
    {
        var food = OutOfPack().Replace(name, string.Empty);
        var bare = StatesBehind().Match(food) is { Success: true } line ? line.Groups["food"].Value : food;
        return bare == name ? string.Empty : bare;
    }

    private static bool IsOnlyPack(string alternative) => OutOfPack().Replace($" {alternative}", string.Empty).Length == 0;
}
