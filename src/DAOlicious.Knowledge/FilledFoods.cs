using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>"Gefüllte Paprika" says that something is in the pepper, but not what: mince, cheese, rice or bread.</summary>
internal static partial class FilledFoods
{
    /// <summary>Whether the line fills a food without a word on the filling ("gefüllt mit Reis", "mit Feta gefüllte Paprika").</summary>
    public static bool LeavesFillingOpen(string line) => Filled().IsMatch(line) && !NamesFilling().IsMatch(line);

    /// <summary>Not a spoon or a jar: "1 Glas, halb gefüllt", "gehäuft gefüllter Löffel".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?<!(?:halb|voll|geh(?:ä|ae)uft|gestrichen|randvoll|nicht|bis\s\p{L}{1,12})\s)gef(?:ü|ue)llt(?:e[mnrs]?)?(?!\p{L})(?!\s+(?:glas|gl(?:ä|ae)ser|dosen?|tassen?|l(?:ö|oe)ffel|el|tl|becher)(?!\p{L}))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Filled();

    [GeneratedRegex(@"(?<!\p{L})(?:mit|f(?:ü|ue)llung)(?!\p{L})|gef(?:ü|ue)llt\p{L}{0,2}\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamesFilling();
}
