using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One recipe line that says what a food lies in ("getrocknete Tomaten in Olivenöl", "Thon im
/// Wasser", "Rindfleisch in Rotwein"). In German the food stands before "in", so the last word,
/// which carries every other name, is only what it was packed or cooked in. The knowledge base
/// rates both like a joined line (<see cref="JoinedFoods"/>); a pack or the shape of a cut
/// ("im Glas", "in Scheiben") is no food and drops out, but never takes a food named with it
/// along ("in Tomaten aus der Dose", "in Speck Scheiben").
/// </summary>
public static partial class FoodInMedium
{
    /// <summary>Last words after "in" that name a shell, a cut, a grade or a pack <see cref="Pack"/> does not cover.</summary>
    private static readonly HashSet<string> PackOrCut = new(
    [
        "pak", "pack", "vakuum", "folie",
        "schale", "schalen", "schote", "schoten", "hülse", "hülsen", "haut",
        "scheiben", "scheibchen", "stück", "stücke", "stücken", "stückchen", "stückli", "würfel", "würfeln", "würfelchen", "würfeli",
        "streifen", "ringe", "ringen", "schnitze", "schnitzen", "tranchen", "stifte", "stiften", "stängeli", "stangen",
        "hälften", "viertel", "vierteln", "achtel", "achteln", "filets", "röschen", "flocken", "flöckchen",
        "späne", "spänen", "spalten", "blättchen", "raspel", "raspeln", "ganzen", "ganzes", "pulver", "pulverform", "qualität",
        "julienne", "rädchen", "rädli", "rauten", "ringli", "halbringe", "halbringen", "halbmonde", "halbmonden",
        "blätter", "blättern", "mocken", "möckli", "brocken", "klötzchen", "segmente", "segmenten", "grösse", "größe",
        "bund", "topf", "töpfchen", "teile", "teilen", "zimmertemperatur", "raumtemperatur", "freilandhaltung", "bodenhaltung",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A pack, also as a compound ("Kochbeutel", "Schraubglas"). A cup only alone or with its
    /// material: an "Eisbecher" is a food.
    /// </summary>
    private const string Pack =
        @"\S*(?:glas|gläsern|dosen?|büchsen?|beuteln?|packung(?:en)?|tube|flaschen?|tetra[\s-]?pac?k|kanister|karton)|(?:(?:plastik|kunststoff|papp)-?)?bechern?";

    [GeneratedRegex($"^(?:{Pack})$", RegexOptions.CultureInvariant)]
    private static partial Regex PackWord();

    /// <summary>What was done with the food: after the medium ("in Rum eingelegt") it hides the medium's own name.</summary>
    private const string Prepared =
        "eingelegt|eingeweicht|eingekocht|mariniert|geschnitten|gezupft|gewürfelt|gehackt|gehobelt|geteilt|zerteilt|zerkleinert"
        + "|gekocht|gegart|gebraten|gebacken|geröstet|gedünstet|aufgelöst|angerührt|getaucht|gewendet|verpackt|abgefüllt|konserviert|abgetropft|gerissen";

    [GeneratedRegex(@"^(?<food>.*?\p{L}.*?)\s+(?:im|in(?:\s+(?:der|dem|den|einer|einem))?)\s+(?<medium>.*\p{L}.*)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex InMedium();

    /// <summary>Not behind "oder": "parmesan frisch oder gehackt" would end in a bare "oder".</summary>
    [GeneratedRegex($@"(?<!\soder)(?:\s+(?:{Prepared}))+$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingPreparation();

    [GeneratedRegex($@"^(?<front>.*?)\b(?:{Prepared})e[nmrs]?\s+\p{{L}}", RegexOptions.CultureInvariant)]
    private static partial Regex PreparedFood();

    /// <summary>The grade of an oil, named behind it ("Olivenöl extra vergine").</summary>
    [GeneratedRegex(@"\s+(?:extra(?:\s+(?:vergine|nativ))?|vergine|nativ)$", RegexOptions.CultureInvariant)]
    private static partial Regex OilGrade();

    /// <summary>"Wasser ohne Salz": what is left out is no part of the medium (<see cref="SaidOfTheFood"/>).</summary>
    [GeneratedRegex(@"\s+ohne\s.*$", RegexOptions.CultureInvariant)]
    private static partial Regex LeftOut();

    /// <summary>"2 EL Wasser": the amount of the medium. A bare number may belong to a cut ("2 Hälften").</summary>
    [GeneratedRegex(@"^(?:(?:ca\.?|circa|etwa)\s+)?(?:\d[\d.,/–-]*|[½¼¾⅓⅔]|eine[mnr]?|wenig|etwas)\s*(?:(?:el|tl|esslöffeln?|teelöffeln?|ml|dl|cl|l|litern?|g|kg|tassen?|prisen?|schuss)\.?\s+)", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingAmount();

    /// <summary>"in Grösse M", "in Bio-Qualität"; only a known grade, so that no food in front of it is lost.</summary>
    [GeneratedRegex(@"^grö(?:ss|ß)e\s+(?:x{0,2}[sl]|m|\d+)(?:\s*[-/]\s*(?:x{0,2}[sl]|m|\d+))?$|^(?:bio|premium|spitzen|top|sushi|sashimi)-qualität$", RegexOptions.CultureInvariant)]
    private static partial Regex Grade();

    /// <summary>
    /// Liquids that name no food of their own: the food's own juice and brine, the sugar syrup of
    /// canned fruit ("Sirup") and salt water ("Lake"). Any other word in front ("Rum Sirup",
    /// "Tomaten Saft") or a "Sud" that is not the food's own names a food, and it is rated.
    /// </summary>
    [GeneratedRegex(@"^(?:(?:(?:eigen|sein|ihr|leicht|mild|natürlich|süß|süss|salzig|gezuckert|ungezuckert)(?:e[mnrs]?)?\s+)*(?:lake|salzlake|saft|sirup)"
        + @"|(?:(?:eigen|sein|ihr)e[mnr]?\s+)+(?:sud|aufguss|aufguß))$", RegexOptions.CultureInvariant)]
    private static partial Regex OwnLiquid();

    /// <summary>The size in front of a cut ("2-cm-würfel"), the only hyphenated word that is not a name.</summary>
    [GeneratedRegex(@"^(?:(?:\d+|cm|mm|mini)-)+", RegexOptions.CultureInvariant)]
    private static partial Regex CutSize();

    /// <summary>
    /// Words that only describe a pack or a cut ("in 1 cm dicken Scheiben"). Any other word in
    /// front of it may be a food and is rated, so a missing adjective leaves a gap, not a false pass.
    /// </summary>
    [GeneratedRegex(@"^(?:\W*\d.*|[\W½¼¾⅓⅔]+|ca\.?|circa|etwa|ungefähr|cm|mm|zentimeter|millimeter|g|kg|ml|dl|cl|l|sehr|nicht|zu|und|je|mini|bio|tetra|zwei|drei|vier"
        + @"|(?:(?:hauch|papier|finger|daumen|mittel|gleich|biss|mund)?(?:dünn|dick|fein|grob|gröber|gro(?:ss|ß)|klein|lang|kurz|breit|schmal|gerecht)"
        + @"|halb|ganz|einzeln|schräg|gleichmä(?:ss|ß)ig|grö(?:ss|ß)er|länglich|rund|quer|gut|best|hoch|höchst|erstklassig|biologisch"
        + @"|geschnitten|geschlossen|verschlossen|frisch|hei(?:ss|ß)|warm|kalt|weich|flüssig)(?:er|st)?(?:e[mnrs]?)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex OnlyDescribes();

    /// <summary>"Rotwein aus der Flasche": the pack belongs to the medium, not to the food in front.</summary>
    [GeneratedRegex($@"\s+(?:aus|von|vom){OfThePack}(?:{Pack}|kühlregal)$", RegexOptions.CultureInvariant)]
    private static partial Regex OutOfPack();

    /// <summary>"Würfel von 2 cm", "Stücke à 50 g".</summary>
    [GeneratedRegex(@"\s+(?:(?:von|à|zu)\s+)?(?:(?:je|ca\.?|etwa)\s+)?\d[\d.,/x–-]*\s*(?:cm|mm|g|kg)$", RegexOptions.CultureInvariant)]
    private static partial Regex SizeBehindCut();

    /// <summary>What joins a second part to a name ("Lachs in Öl", "Wasser mit Salz"): the part in front is the name.</summary>
    [GeneratedRegex(@"\s+(?:im|in|mit|ohne|und|aus|von|vom)\s.*$", RegexOptions.CultureInvariant)]
    private static partial Regex SecondPart();

    /// <summary>A state and no food: "Mais in der Dose oder tiefgekühlt" is corn both times.</summary>
    [GeneratedRegex(@"^(?:tk|(?<stem>tiefgekühlt|tiefgefroren|gefroren|frisch|getrocknet|roh|gekocht|vorgekocht|gegart|vorgegart"
        + @"|passiert|püriert|gemahlen|gerieben|geraspelt|gehobelt|gehackt|gewürfelt|geschnitten|geschält|ungeschält|gesalzen|ungesalzen)(?:e[nmrs]?)?)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex OnlyState();

    /// <summary>True for a state that <see cref="Alternatives"/> gives the food named before it.</summary>
    internal static bool IsState(string alternative) => OnlyState().IsMatch(alternative);

    /// <summary>
    /// The food first, then every medium that is a food of its own; an empty list when the
    /// canonical name says neither what the food lies in nor, behind it, its pack or state.
    /// </summary>
    public static IReadOnlyList<string> Parts(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return [.. PartsAsWritten(canonicalName).Select(p => p.Name)];
    }

    /// <summary><see cref="Parts"/>, each with the words of the line it was read from.</summary>
    internal static IReadOnlyList<FoodPart> PartsAsWritten(string canonicalName)
    {
        var name = canonicalName.Trim();
        if (InMedium().Match(name) is not { Success: true } line
            || DescribesNextFood(line.Groups["medium"].Value))
        {
            var whole = FromPickleJar(name) ?? StateInFront(name);
            return whole == name ? [] : [new(whole, name)];
        }

        // "Tomaten in Scheiben in Öl" names a cut and then the medium.
        var rest = line.Groups["medium"].Value;
        var media = MediumOf(rest) is not null && PartsAsWritten(rest) is { Count: > 0 } several ? several : [new(rest, rest)];
        var food = line.Groups["food"].Value;
        var packed = food + PackBehindMedium(rest);

        // "Reis mit Zwiebeln im Glas": the jar is the onions', and without it they would count as fresh.
        var front = FromPickleJar(packed) ?? (SoldPickled().IsMatch(BehindLastMit(packed)) ? packed : food);
        List<FoodPart> foods = [new(front, food), .. media.SelectMany(InMediumOf).Where(m => m.Name.Length > 0 && !OwnLiquid().IsMatch(m.Name))];
        return foods.Count == 1 && SoldPickled().IsMatch(front) ? [] : foods;
    }

    /// <summary>The foods of one medium; a name that was rewritten keeps the words it came from.</summary>
    private static IEnumerable<FoodPart> InMediumOf(FoodPart medium) =>
        medium.Name.Split(" mit ").Select(m => new FoodPart(
            FromPickleJar(m.Trim()) ?? WithoutPack(m),
            medium.Name == medium.Written ? m : medium.Written));

    /// <summary>
    /// "in Öl eingelegte Tomaten": the medium belongs to a food that follows it. "In aufgelöster
    /// Butter", "in fein gehackter Petersilie" and "in Butter mit gehackter Petersilie" name nothing
    /// in front, so they are the medium.
    /// </summary>
    private static bool DescribesNextFood(string medium) =>
        PreparedFood().Match(medium) is { Success: true } prepared
            && BehindLastMit(prepared.Groups["front"].Value).Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(w => !OnlyDescribes().IsMatch(w));

    internal static string BehindLastMit(string front) => $" {front}".Split(" mit ")[^1];

    /// <summary>
    /// True when the line says behind the medium that the food was pickled or marinated ("Zwiebeln in
    /// Öl eingelegt"). <see cref="Parts"/> drops that word; in a name it stays and is read there.
    /// </summary>
    public static bool IsPickled(string canonicalName) =>
        Parts(canonicalName) is { Count: > 0 } parts
            && canonicalName.Split(' ').Any(w => w is "eingelegt" or "mariniert"
                && !parts.Any(p => p.Split(' ').Contains(w)));

    /// <summary>
    /// What stands behind the medium and holds for the food in front too: what is left out ("ohne
    /// Salz") and the animal ("in Streifen vom Rind"); empty when the line says neither.
    /// </summary>
    public static string SaidOfTheFood(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return InMedium().Match(canonicalName.Trim()) is { Success: true } line
            ? OfTheFood().Match(line.Groups["medium"].Value).Value
            : string.Empty;
    }

    /// <summary>"Streifen vom Rind": a cut that names the animal of the food in front, no second food.</summary>
    public static bool IsCutOfTheFood(string medium)
    {
        ArgumentNullException.ThrowIfNull(medium);
        return OfTheFood().Match(medium) is { Success: true } said && WithoutPack(medium[..said.Index]).Length == 0;
    }

    [GeneratedRegex(@"\s+(?:ohne|vom|von)\s.*$", RegexOptions.CultureInvariant)]
    private static partial Regex OfTheFood();

    /// <summary>
    /// "Thunfisch in Öl oder Wasser" offers two media of one food, not water instead of tuna: a
    /// medium or a bare state after "oder" takes over the food named before it. A bare liquid does
    /// so only after another liquid: in "Butter in Stückchen oder Öl" the oil is the other choice.
    /// </summary>
    public static IReadOnlyList<string> Alternatives(IReadOnlyList<string> alternatives)
    {
        ArgumentNullException.ThrowIfNull(alternatives);
        var result = new List<string>();
        var food = string.Empty;
        var liesInLiquid = false;
        foreach (var alternative in alternatives)
        {
            if (food.Length > 0 && OnlyState().Match(alternative) is { Success: true } state)
            {
                // This is the key to look up, where the last word carries the name; StateBehind builds the shown one.
                var stem = state.Groups["stem"].Value;
                result.Add(stem.Length > 0 ? WithStateInFront($"{stem}e", food) : $"{alternative} {food}");
                continue;
            }

            if (food.Length > 0 && IsOnlyPack(alternative))
            {
                result.Add($"{food} {alternative}");
                continue;
            }

            var medium = LeadingIn().Replace(alternative, string.Empty);
            var saysIn = medium.Length < alternative.Length && !DescribesNextFood(medium);
            if (food.Length > 0 && (saysIn || WithoutPack(medium).Length == 0 || (liesInLiquid && IsPlainLiquid(medium))))
            {
                result.Add(saysIn ? $"{food} {alternative}" : $"{food} in {medium}");
                liesInLiquid = IsPlainLiquid(medium);
                continue;
            }

            var line = InMedium().Match(alternative);
            var hasFood = line.Success && !DescribesNextFood(line.Groups["medium"].Value);
            food = hasFood ? line.Groups["food"].Value : BareFood(alternative);
            liesInLiquid = hasFood && IsPlainLiquid(line.Groups["medium"].Value);
            result.Add(alternative);
        }

        return result;
    }

    [GeneratedRegex(@"^(?:im|in(?:\s+(?:der|dem|den|einer|einem))?)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingIn();

    /// <summary>
    /// "Mais, tiefgekühlt": how a state that took over its food (<see cref="Alternatives"/>) is
    /// shown, because the ending in front ("tiefgekühlte Mais") would need the food's gender.
    /// </summary>
    public static string StateBehind(string alternative)
    {
        ArgumentNullException.ThrowIfNull(alternative);
        return alternative.Split(' ', 2) is [var first, var food] && OnlyState().Match(first).Groups["stem"] is { Success: true } stem
            ? $"{food.Replace($"{With}{first} ", With, StringComparison.Ordinal)}, {stem.Value}"
            : alternative;
    }

    private const string With = " mit ";

    /// <summary>
    /// "Reis mit Rindfleisch in Streifen oder getrocknet": it is open which food the state is said of, so each gets it
    /// and the stricter one counts.
    /// </summary>
    private static string WithStateInFront(string state, string food) =>
        $"{state} {food.Replace(With, $"{With}{state} ", StringComparison.Ordinal)}";

    /// <summary>
    /// True for a medium that is no food to choose instead. Only the name itself counts: "Lachs in
    /// Öl" is salmon, "Wasser aus der Dose" is water.
    /// </summary>
    private static bool IsPlainLiquid(string medium)
    {
        var name = OilGrade().Replace(TrailingPreparation().Replace(SecondPart().Replace(medium, string.Empty), string.Empty), string.Empty);
        return OwnLiquid().IsMatch(name)
            || name.EndsWith("wasser", StringComparison.Ordinal) || name.EndsWith("öl", StringComparison.Ordinal);
    }

    /// <summary>
    /// The medium without its preparation, pack, cut and grade; empty when nothing else is named.
    /// What stands in front of a pack or cut and does not just describe it is a food and stays.
    /// </summary>
    private static string WithoutPack(string medium)
    {
        var name = LeadingAmount().Replace(LeftOut().Replace(medium.Trim(), string.Empty), string.Empty);
        for (var before = string.Empty; before != name;)
        {
            before = name;
            name = TrailingPreparation().Replace(name, string.Empty);
            name = OutOfPack().Replace(name, string.Empty);
            name = OilGrade().Replace(name, string.Empty);
            var cut = SizeBehindCut().Replace(name, string.Empty);
            var words = cut.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 0 && (PackOrCut.Contains(CutSize().Replace(words[^1], string.Empty)) || PackWord().IsMatch(words[^1])))
            {
                // "Rotwein bester Qualität": the wine stays, what describes the grade goes.
                name = string.Join(' ', words[..^1].Reverse()
                    .SkipWhile(w => OnlyDescribes().IsMatch(CutSize().Replace(w, string.Empty))).Reverse());
            }
        }

        return name.Any(char.IsLetter) && !Grade().IsMatch(name) ? name : string.Empty;
    }
}
