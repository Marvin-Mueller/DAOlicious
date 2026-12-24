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
    /// The ranges say where they stand, so that <see cref="LeavesOpen"/> finds what was not understood.
    /// </summary>
    /// <param name="line">The recipe line.</param>
    /// <param name="meat">The canonical name of the meat.</param>
    /// <param name="onlyDescribes">Whether a text names no food.</param>
    public static IReadOnlyList<(string State, Range At)> In(string? line, string meat, Func<string, bool> onlyDescribes)
    {
        var name = LastWord(meat);
        if (string.IsNullOrEmpty(line) || name.Length == 0
            || line.LastIndexOf(name, StringComparison.OrdinalIgnoreCase) is not (>= 0 and var start))
        {
            return [];
        }

        var states = new List<(string State, Range At)>();
        if (PackInFront().Match(line[..start]) is { Success: true } pack)
        {
            states.Add((Can, pack.Index..start));
        }

        // Behind the name itself the canonical name has said it all, so only what a bracket or comma sets apart is read,
        // and not when that is said of a second food ("Rindersteak und Paprika (Glas)").
        var behind = PartsOf(line, start + name.Length).ToList();
        if (SecondFood().Match(behind[0].Text) is { Success: true } second && !onlyDescribes(second.Groups["food"].Value))
        {
            return states;
        }

        foreach (var (at, part) in behind.Skip(1).Where(p => p.Text.Length > 0))
        {
            if (OnlyPack().IsMatch(part))
            {
                // "1 Dose (400 g) Tomaten"
                if (PackSize().IsMatch(line[(at + part.Length)..]))
                {
                    break;
                }

                states.Add((Can, at..(at + part.Length)));
            }
            else if (IsSaidOfTheMeat(part))
            {
                states.AddRange(State().Matches(part).Where(m => !Negated().IsMatch(part[..m.Index]))
                    .Select(m => (Spelled(m.Value), (at + m.Index)..(at + m.Index + m.Length))));
            }
            else if (!Aside().IsMatch(part) && !onlyDescribes(part))
            {
                break;
            }
        }

        return states;
    }

    private static string LastWord(string meat) => meat.Trim().Split(' ')[^1];

    /// <summary>The pieces between commas and brackets, trimmed, and where each starts in the line.</summary>
    private static IEnumerable<(int At, string Text)> PartsOf(string line, int from)
    {
        foreach (var end in Separator().Matches(line, from).Select(m => (At: m.Index, Next: m.Index + m.Length)).Append((At: line.Length, Next: line.Length)))
        {
            var text = line[from..end.At];
            yield return (from + text.Length - text.TrimStart().Length, text.Trim());
            from = end.Next;
        }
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

    /// <summary>"nicht gereift", "nicht geräuchert oder gepökelt", "keine Dose", "nicht aus der Dose".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:nicht|nie|kein\p{L}*|ohne|weder|statt)\s+(?:\p{L}+\s+)?(?:(?:\p{L}*ge\p{L}+t|mariniert|abgehangen|eingelegt|aus|der|dem|einer|oder|und|noch|/)\s+)*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Negated();

    [GeneratedRegex(@"^(?:[\d.,–-]+|gut|lange?|lang|kurz|sehr|leicht|mild|stark|schon|bereits|fertig|selbst|am|knochen|trocken|nass|frisch|roh|evtl\.?|optional|nach|belieben|tage?n?|wochen?|monaten?|stunden|mindestens|mind\.?|ca\.?|und|oder|nicht|noch)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex How();

    /// <summary>An amount, an origin or a purpose tells more of the meat and names no second food ("à 200 g", "vom Metzger").</summary>
    [GeneratedRegex(@"^(?:(?:à|je|ca\.?|etwa|zimmerwarm|am|im|in|vom|von|aus|beim|über|seit|nach|zum|zur|für)\s|[\d.,/½¼¾–-]+\s*(?:g|kg|cm|mm|stück|stk\.?|scheiben?)(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Aside();

    [GeneratedRegex(@"(?:(?<!\p{L})(?:und|oder|sowie|plus|mit(?!\s+(?:knochen|haut|fett|fettrand|schwarte)(?!\p{L})))\s|[+/&])\s*(?<food>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecondFood();

    private const string Pack = "(?:dosen?|büchsen?|konserven?|glas|gläsern?)";

    [GeneratedRegex($@"(?<!\p{{L}}){Pack}\s+(?:\([^()]*\)\s*)?(?:à\s+\d+\s*k?g\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackInFront();

    [GeneratedRegex($@"^(?:(?:aus|in|im|von|vom)\s+)?(?:(?:der|dem|einer|einem)\s+)?(?:\d+\s+)?(?:(?:kleinen?|gro(?:ss|ß)en?)\s+)?{Pack}(?:\s+(?:à|zu|von|ca\.?)?\s*\d.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyPack();
}
