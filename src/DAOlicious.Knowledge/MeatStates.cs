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
    /// <param name="named">Whether a single word is a meat, another food or nothing to eat.</param>
    public static IReadOnlyList<(string State, Range At)> In(string? line, string meat, Func<string, bool> onlyDescribes, Func<string, Named> named)
    {
        var name = LastWord(meat);
        if (string.IsNullOrEmpty(line) || name.Length == 0
            || line.LastIndexOf(name, StringComparison.OrdinalIgnoreCase) is not (>= 0 and var start))
        {
            return [];
        }

        var states = new List<(string State, Range At)>();
        // "1 Dose T-Bone Steak": the cut starts before its last word. In "1 dose rumpsteak" the name holds the pack itself.
        var cutStart = SighiProfileRepository.IsBeefCut(meat) && line.LastIndexOf(meat, StringComparison.OrdinalIgnoreCase) is >= 0 and var whole ? whole : start;
        if (PackInFront().Match(line[..cutStart]) is { Success: true } pack)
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
            else if (!NamesAnotherFood(part) && IsSaidOfTheMeat(part))
            {
                states.AddRange(State().Matches(part)
                    .Where(m => !IsNegated(part[..m.Index], m.Value) && !IsWipedDry(line, at + m.Index, m.Value, part))
                    .Select(m => (Spelled(m.Value), (at + m.Index)..(at + m.Index + m.Length))));
            }
            else if (NamesAnotherFood(part) || (!Aside().IsMatch(part) && !onlyDescribes(part)))
            {
                break;
            }
        }

        return states;

        // "à 200 g" tells more of the meat, "100 g Mais" is the next food.
        bool NamesAnotherFood(string part)
        {
            return Amount().IsMatch(part) && Word().Matches(part).Any(w => named(w.Value) != Named.Nothing);
        }
    }

    /// <summary>
    /// "nicht geräuchert", "ohne lange Reifung". A word behind "ohne" is what is left out and ends what is negated:
    /// "ohne Knochen aus der Dose" and "ohne gewürze mariniert" leave out only the bone and the spices. It belongs to
    /// the negation only right in front of the state, as a word for how long or how much or in front of the name of
    /// a process ("ohne künstliche Reifung"); no capital letter is asked for, because lines in small letters have none.
    /// </summary>
    private static bool IsNegated(string inFront, string state) =>
        Negated().Match(inFront) is { Success: true } negated
        && !(negated.Groups["thing"] is { Success: true } thing
            && (WholePartOfTheAnimal().IsMatch(thing.Value)
                || (negated.Value.StartsWith("ohne", StringComparison.OrdinalIgnoreCase)
                    && !(string.IsNullOrWhiteSpace(inFront[(thing.Index + thing.Length)..]) && (HowLongOrMuch().IsMatch(thing.Value) || (Process().IsMatch(state) && DescribesAProcess().IsMatch(thing.Value)))))));

    /// <summary>"gewaschen, getrocknet", "mit Küchenpapier getrocknet": dry on the outside only.</summary>
    private static bool IsWipedDry(string line, int at, string state, string part) =>
        PlainDried().IsMatch(state) && (WipedDry().IsMatch(part) || WipedDry().IsMatch(line[..at]));

    private static string LastWord(string meat) => meat.Trim().Split(' ')[^1];

    /// <summary>The pieces between commas and brackets, trimmed, and where each starts in the line.</summary>
    private static IEnumerable<(int At, string Text)> PartsOf(string line, int from)
    {
        foreach (var (end, next) in Separator().Matches(line, from).Select(m => (m.Index, m.Index + m.Length)).Append((line.Length, line.Length)))
        {
            var text = line[from..end];
            yield return (from + text.Length - text.TrimStart().Length, text.Trim());
            from = next;
        }
    }

    /// <summary>
    /// "mariniert in Rotwein", "gut abgehangen", "in Rotwein mariniert", but not "gereifter Käse" or "Lachs geräuchert".
    /// What is only possible ("evtl. geräuchert", "frisch oder geräuchert") is left to <see cref="LeavesOpen"/>.
    /// </summary>
    private static bool IsSaidOfTheMeat(string part) =>
        State().Match(part) is { Success: true } state && !OnlyPossible().IsMatch(part)
            && (part[..state.Index].Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => How().IsMatch(w)) || Aside().IsMatch(part));

    private static string Spelled(string state) =>
        state.EndsWith("aged", StringComparison.OrdinalIgnoreCase) ? "dry aged" : state.ToUpperInvariant() switch
        {
            "EINGELEGT" => "mariniert",
            "ABGEHANGEN" or "TROCKEN-GEREIFT" or "NASS-GEREIFT" => "gereift",
            _ => state,
        };

    [GeneratedRegex(@"[,;()\[\]]|\s[–—-]\s", RegexOptions.CultureInvariant)]
    private static partial Regex Separator();

    /// <summary>Only without an ending: "gereifter" opens the name of another food.</summary>
    [GeneratedRegex("""
        (?<![\p{L}-])(?:(?:dry|wet)[ -]?aged|(?:trocken|nass)-?gereift|(?:(?:luft|kalt|heiss|heiß)-?)?(?:gereift|getrocknet|gedörrt|geräuchert)|abgehangen|gepökelt|mariniert|eingelegt
        |reif|gebeizt|aufgewärmt|fermentiert|vom[ ]vortag)(?![\p{L}-])
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex State();

    /// <summary>"nicht gereift", "nicht geräuchert oder gepökelt", "keine Dose", "nicht aus der Dose".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:nicht|nie|kein\p{L}*|ohne|weder|statt)\s+(?:(?<thing>\p{L}+)\s+)?(?:(?:\p{L}*ge\p{L}+t|mariniert|abgehangen|eingelegt|aus|der|dem|einer|oder|und|noch|/)\s+)*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Negated();

    /// <summary>"ohne lange Reifung", "ohne weitere Marinade", "ohne zu räuchern".</summary>
    [GeneratedRegex(@"^(?:(?:lang|länger|kurz|gro(?:ss|ß)|viel|jed|jeglich|weiter|zusätzlich|vorherig|extra|besonder)\p{L}{0,2}|zu)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HowLongOrMuch();

    [GeneratedRegex("(?:ung|räuchern|pökeln|aging|marinade|fermentation)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Process();

    /// <summary>An adjective has an ending and no capital: "ohne Gewürze Reifung" leaves out the spices.</summary>
    [GeneratedRegex(@"^(?:\p{Ll}+e[mnrs]?|[Dd]ry|[Ww]et)$", RegexOptions.CultureInvariant)]
    private static partial Regex DescribesAProcess();

    [GeneratedRegex(@"^(?:[\d.,–-]+|gut|lange?|lang|kurz|sehr|leicht|mild|stark|schon|bereits|fertig|selbst|am|knochen|trocken|nass|frisch|roh|nach|tage?n?|wochen?|monaten?|stunden|mindestens|mind\.?|ca\.?|und|nicht|noch)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex How();

    /// <summary>An amount, an origin or a purpose tells more of the meat and names no second food ("à 200 g", "vom Metzger").</summary>
    [GeneratedRegex($@"^(?:(?:zimmerwarm|am|im|in|vom|von|aus|beim|über|seit|nach|zum|zur|für)\s|{AnAmount})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Aside();

    private const string AnAmount = @"(?:(?:à|je|ca\.?|etwa)\s+)*[\d.,/½¼¾–-]+\s*(?:g|kg|cm|mm|stück|stk\.?|scheiben?)(?!\p{L})";

    [GeneratedRegex($"^{AnAmount}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Amount();

    [GeneratedRegex(@"(?<!\p{L})(?:evtl|eventuell|ggf|gegebenenfalls|optional|wahlweise|vielleicht|nach\s+(?:belieben|wunsch|geschmack)|(?:frisch|roh)\s+(?:oder|bzw\.?|/)|(?:oder|bzw\.?|/)\s+(?:frisch|roh))(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyPossible();

    /// <summary>What a cut comes with; it is no second food.</summary>
    [GeneratedRegex($"^(?:{PartsOfTheAnimal})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WholePartOfTheAnimal();

    private const string PartsOfTheAnimal = "knochen|haut|fett(?:rand|deckel|schicht)?|schwarte|bein|kruste|sehnen?";

    [GeneratedRegex($@"(?:(?<!\p{{L}})(?:und|oder|sowie|plus|mit(?!\s+(?:{PartsOfTheAnimal})(?!\p{{L}})))\s|[+/&])\s*(?<food>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecondFood();

    private const string Pack = "(?:dosen?|büchsen?|konserven?|glas|gläsern?)";

    [GeneratedRegex($@"(?<!\p{{L}}){Pack}\s+(?:\([^()]*\)\s*)?(?:à\s+\d+\s*k?g\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackInFront();

    [GeneratedRegex($@"^(?:(?:aus|in|im|von|vom)\s+)?(?:(?:der|dem|einer|einem)\s+)?(?:\d+\s+)?(?:(?:kleinen?|gro(?:ss|ß)en?)\s+)?{Pack}(?:\s+(?:à|zu|von|ca\.?)?\s*\d.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyPack();
}
