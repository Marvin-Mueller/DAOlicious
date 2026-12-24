using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// How a meat is kept when the line says it apart from the name: in a bracket, behind a comma or as the pack in front
/// ("Rindersteak, gut abgehangen", "Rinderragout (Dose)", "1 Dose Rinderragout"). The parser leaves these words out of
/// the canonical name. Ingest only.
/// </summary>
internal static partial class MeatStates
{
    private const string Can = "aus der dose";

    /// <summary>
    /// The states the line gives to <paramref name="meat"/>, spelled like behind a name ("geräuchert"). What follows
    /// another food is said of that one: "Rindersteak, gereifter Käse" and "Rindersteak, Lachs, geräuchert" give none.
    /// </summary>
    /// <param name="line">The recipe line.</param>
    /// <param name="meat">The canonical name of the meat.</param>
    /// <param name="onlyDescribes">Whether a text names no food.</param>
    public static IReadOnlyList<string> In(string? line, string meat, Func<string, bool> onlyDescribes)
    {
        var name = meat.Trim().Split(' ')[^1];
        if (string.IsNullOrEmpty(line) || name.Length == 0
            || line.LastIndexOf(name, StringComparison.OrdinalIgnoreCase) is not (>= 0 and var start))
        {
            return [];
        }

        var states = new List<string>();
        if (PackInFront().IsMatch(line[..start]))
        {
            states.Add(Can);
        }

        // Behind the name itself the canonical name has said it all, so only what a bracket or comma sets apart is read.
        foreach (var part in Separator().Split(line[(start + name.Length)..]).Skip(1).Select(p => p.Trim()).Where(p => p.Length > 0))
        {
            if (OnlyPack().IsMatch(part))
            {
                states.Add(Can);
            }
            else if (IsSaidOfTheMeat(part))
            {
                states.AddRange(State().Matches(part).Where(m => !Negated().IsMatch(part[..m.Index])).Select(m => Spelled(m.Value)));
            }
            else if (!Aside().IsMatch(part) && !onlyDescribes(part))
            {
                break;
            }
        }

        return [.. states.Distinct()];
    }

    /// <summary>
    /// "mariniert in Rotwein", "gut abgehangen", "in Rotwein mariniert", but not "gereifter Käse" or "Lachs geräuchert".
    /// </summary>
    private static bool IsSaidOfTheMeat(string part) =>
        State().Match(part) is { Success: true } state
            && (part[..state.Index].Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => How().IsMatch(w)) || Aside().IsMatch(part));

    private static string Spelled(string state) =>
        state.StartsWith("dry", StringComparison.OrdinalIgnoreCase) ? "dry aged" : state.ToUpperInvariant() switch
        {
            "EINGELEGT" => "mariniert",
            "ABGEHANGEN" => "gereift",
            _ => state,
        };

    [GeneratedRegex(@"[,;()\[\]]|\s[–-]\s", RegexOptions.CultureInvariant)]
    private static partial Regex Separator();

    /// <summary>Only without an ending: "gereifter" opens the name of another food.</summary>
    [GeneratedRegex("""
        (?<![\p{L}-])(?:dry[ -]?aged|(?:(?:luft|kalt|heiss|heiß)-?)?(?:gereift|getrocknet|gedörrt|geräuchert)|abgehangen|gepökelt|mariniert|eingelegt
        |reif|gebeizt|aufgewärmt|fermentiert|vom[ ]vortag)(?![\p{L}-])
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex State();

    [GeneratedRegex(@"(?<!\p{L})nicht\s+(?:\p{L}+\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Negated();

    [GeneratedRegex(@"^(?:[\d.,–-]+|gut|lange?|lang|kurz|sehr|leicht|mild|stark|schon|bereits|fertig|selbst|am|knochen|trocken|nass|frisch|roh|evtl\.?|optional|nach|belieben|tage?n?|wochen?|monaten?|stunden|mindestens|mind\.?|ca\.?|und|oder|nicht|noch)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex How();

    /// <summary>An amount, an origin or a purpose tells more of the meat and names no second food ("à 200 g", "vom Metzger").</summary>
    [GeneratedRegex(@"^(?:(?:à|je|ca\.?|etwa|zimmerwarm|am|im|in|vom|von|aus|beim|über|seit|nach|zum|zur|für)\s|[\d.,/½¼¾–-]+\s*(?:g|kg|cm|mm|stück|stk\.?|scheiben?)(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Aside();

    private const string Pack = "(?:dosen?|büchsen?|konserven?|glas|gläsern?)";

    [GeneratedRegex($@"(?<!\p{{L}}){Pack}\s+(?:\([^()]*\)\s*)?(?:à\s+\d+\s*k?g\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackInFront();

    [GeneratedRegex($@"^(?:(?:aus|in|im|von|vom)\s+)?(?:(?:der|dem|einer|einem)\s+)?(?:\d+\s+)?(?:(?:kleinen?|gro(?:ss|ß)en?)\s+)?{Pack}(?:\s+(?:à|zu|von|ca\.?)?\s*\d.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyPack();
}
