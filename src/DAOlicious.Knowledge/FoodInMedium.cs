using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One recipe line that says what a food lies in ("getrocknete Tomaten in Olivenöl", "Thon im
/// Wasser", "Rindfleisch in Rotwein"). In German the food stands before "in", so the last word,
/// which carries every other name, is only what it was packed or cooked in. The knowledge base
/// rates both like a joined line (<see cref="JoinedFoods"/>); a pack or the shape of a cut
/// ("im Glas", "in Scheiben") is no food and drops out.
/// </summary>
public static partial class FoodInMedium
{
    /// <summary>Last words after "in" that name a pack, a shell, a cut or a grade.</summary>
    private static readonly HashSet<string> PackOrCut = new(
    [
        "glas", "gläsern", "dose", "dosen", "büchse", "büchsen", "beutel", "beuteln", "packung", "tube", "flasche",
        "tetrapak", "tetrapack", "tetra-pak", "tetra-pack", "pak", "pack", "vakuum", "folie",
        "schale", "schalen", "schote", "schoten", "hülse", "hülsen", "haut",
        "scheiben", "scheibchen", "stück", "stücke", "stücken", "stückchen", "stückli", "würfel", "würfeln", "würfelchen", "würfeli",
        "streifen", "ringe", "ringen", "schnitze", "schnitzen", "tranchen", "stifte", "stiften", "stängeli", "stangen",
        "hälften", "viertel", "vierteln", "achtel", "achteln", "filets", "röschen", "flocken", "flöckchen",
        "späne", "spänen", "spalten", "blättchen", "raspel", "raspeln", "ganzen", "ganzes", "pulverform", "qualität",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>What was done with the food: after the medium ("in Rum eingelegt") it hides the medium's own name.</summary>
    private const string Prepared =
        "eingelegt|eingeweicht|eingekocht|mariniert|geschnitten|gezupft|gewürfelt|gehackt|gehobelt|geteilt|zerteilt|zerkleinert"
        + "|gekocht|gegart|gebraten|gebacken|geröstet|gedünstet|aufgelöst|angerührt|getaucht|gewendet|verpackt|abgefüllt|konserviert";

    [GeneratedRegex(@"^(?<food>.*?\p{L}.*?)\s+(?:im|in(?:\s+(?:der|dem|den|einer|einem))?)\s+(?<medium>.*\p{L}.*)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex InMedium();

    [GeneratedRegex($@"(?:\s+(?:{Prepared}))+$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingPreparation();

    /// <summary>"in Öl eingelegte Tomaten": the medium belongs to a food that follows it.</summary>
    [GeneratedRegex($@"\b(?:{Prepared})e[nmrs]?\s+\p{{L}}", RegexOptions.CultureInvariant)]
    private static partial Regex DescribesNextFood();

    /// <summary>"in Grösse M", "in Bio-Qualität": any word may stand in front of "Qualität".</summary>
    [GeneratedRegex(@"\bgrö(?:ss|ß)e\b|-qualität$", RegexOptions.CultureInvariant)]
    private static partial Regex Grade();

    /// <summary>
    /// Liquids that name no food of their own: the food's own juice and brine, the sugar syrup of
    /// canned fruit ("Sirup") and salt water ("Lake"). Any other word in front ("Rum Sirup",
    /// "Tomaten Saft") or a "Sud" that is not the food's own names a food, and it is rated.
    /// </summary>
    [GeneratedRegex(@"^(?:(?:(?:eigen|leicht|mild|natürlich|süß|süss|salzig|gezuckert|ungezuckert)(?:e[mnrs]?)?\s+)*(?:lake|salzlake|saft|sirup)"
        + @"|eigene[mnr]?\s+(?:sud|aufguss|aufguß))$", RegexOptions.CultureInvariant)]
    private static partial Regex OwnLiquid();

    /// <summary>The size in front of a cut ("2-cm-würfel"), the only hyphenated word that is not a name.</summary>
    [GeneratedRegex(@"^(?:(?:\d+|cm|mm|mini)-)+", RegexOptions.CultureInvariant)]
    private static partial Regex CutSize();

    /// <summary>A state and no food: "Mais in der Dose oder tiefgekühlt" is corn both times.</summary>
    [GeneratedRegex(@"^(?:tk|(?<stem>tiefgekühlt|tiefgefroren|gefroren|frisch|getrocknet|roh)(?:e[nmrs]?)?)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex OnlyState();

    /// <summary>
    /// The food first, then every medium that is a food of its own; an empty list when the
    /// canonical name does not say what the food lies in.
    /// </summary>
    public static IReadOnlyList<string> Parts(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        if (InMedium().Match(canonicalName.Trim()) is not { Success: true } line
            || DescribesNextFood().IsMatch(line.Groups["medium"].Value))
        {
            return [];
        }

        // "Tomaten in Scheiben in Öl" names a cut and then the medium.
        var rest = line.Groups["medium"].Value;
        var media = Parts(rest) is { Count: > 0 } several ? several : [rest];
        return [line.Groups["food"].Value,
            .. media.Select(m => TrailingPreparation().Replace(m, string.Empty)).Where(IsFood)];
    }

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
                // The last word carries the name, so the state goes in front of the food.
                var stem = state.Groups["stem"].Value;
                result.Add(stem.Length > 0 ? $"{stem}e {food}" : $"{alternative} {food}");
                continue;
            }

            var medium = LeadingIn().Replace(alternative, string.Empty);
            var saysIn = medium.Length < alternative.Length && !DescribesNextFood().IsMatch(medium);
            if (food.Length > 0 && (saysIn || PackOrCut.Contains(medium) || (liesInLiquid && IsPlainLiquid(medium))))
            {
                result.Add($"{food} in {medium}");
                liesInLiquid = IsPlainLiquid(medium);
                continue;
            }

            var line = InMedium().Match(alternative);
            var hasFood = line.Success && !DescribesNextFood().IsMatch(line.Groups["medium"].Value);
            food = hasFood ? line.Groups["food"].Value : string.Empty;
            liesInLiquid = hasFood && IsPlainLiquid(line.Groups["medium"].Value);
            result.Add(alternative);
        }

        return result;
    }

    [GeneratedRegex(@"^(?:im|in(?:\s+(?:der|dem|den|einer|einem))?)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingIn();

    private static bool IsPlainLiquid(string medium)
    {
        var name = TrailingPreparation().Replace(medium, string.Empty);
        var word = LastWord(name);
        return OwnLiquid().IsMatch(name)
            || word.EndsWith("wasser", StringComparison.Ordinal) || word.EndsWith("öl", StringComparison.Ordinal);
    }

    private static bool IsFood(string medium) =>
        LastWord(medium) is { Length: > 0 } word
            && !PackOrCut.Contains(CutSize().Replace(word, string.Empty))
            && !Grade().IsMatch(medium)
            && !OwnLiquid().IsMatch(medium);

    /// <summary>The last word with its hyphens: the "Rum" in "Rum-Sirup" is what counts.</summary>
    private static string LastWord(string name) =>
        name.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault(w => w.Any(char.IsLetter)) ?? string.Empty;
}
