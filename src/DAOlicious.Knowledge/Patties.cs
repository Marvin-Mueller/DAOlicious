using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Plätzchen" behind meat, fish or a vegetable is a fried patty, no biscuit [LKB]: "Fisch-Plätzchen" reads
/// "fischbratplätzchen", so the fish still counts and the biscuit swap does not. Potato patties and the spice
/// mix for biscuits have entries of their own and are only joined. Foods that are just as often baked sweet
/// (carrot, pumpkin, oats, cheese) are left out, and so are chocolate drops, "Linsen" only by their shape.
/// </summary>
internal static partial class Patties
{
    [GeneratedRegex(
        @"(?<own>kartoffel|reibe)(?:-|\s)?pl(?:ä|ae)tzchen" +
        @"|(?<food>hack|fleisch|rinder|geflügel|gefluegel|hähnchen|haehnchen|puten|fisch|lachs|forellen|krabben|garnelen" +
        @"|gemüse|gemuese|zucchini|brokkoli|broccoli|spinat|mangold|lauch|kohl|kohlrabi|sellerie|auberginen|pilz|champignon" +
        @"|(?<!(?:schoko(?:laden?)?|kakao)[-\s]?)linsen|erbsen|tofu|grünkern|gruenkern)(?:-|\s)?pl(?:ä|ae)tzchen" +
        @"|pl(?:ä|ae)tzchen(?:-|\s)?(?<spice>gewürz|gewuerz)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    public static string Respell(string text) => Name().Replace(text, m =>
        m.Groups["own"].Value + (m.Groups["food"].Success ? m.Groups["food"].Value + "brat" : string.Empty)
        + (m.Groups["spice"].Success ? "plätzchengewürz" : "plätzchen"));
}
