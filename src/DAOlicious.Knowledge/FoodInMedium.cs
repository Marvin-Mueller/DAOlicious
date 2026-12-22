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
    /// <summary>
    /// Last words after "in" that name no food of their own: packs, the food's own juice, brine
    /// or shell, cuts and grades. Bare "Sirup" is the sugar syrup of canned fruit and "Lake" salt
    /// water; a named juice, syrup or marinade ("Zitronensaft") is a food and is not listed.
    /// </summary>
    private static readonly HashSet<string> NoFood = new(
    [
        "glas", "gläsern", "dose", "dosen", "büchse", "büchsen", "beutel", "beuteln", "packung", "tube", "flasche",
        "tetrapak", "tetrapack", "vakuum", "folie",
        "lake", "salzlake", "saft", "sirup", "schale", "schalen", "schote", "schoten", "hülse", "hülsen", "haut",
        "scheiben", "scheibchen", "stücke", "stücken", "stückchen", "stückli", "würfel", "würfeln", "würfelchen", "würfeli",
        "streifen", "ringe", "ringen", "schnitze", "schnitzen", "tranchen", "stifte", "stiften", "stängeli", "stangen",
        "hälften", "viertel", "vierteln", "achtel", "achteln", "filets", "röschen", "flocken", "pulverform", "qualität",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>What was done with the food: after the medium ("in Rum eingelegt") it hides the medium's own name.</summary>
    private const string Prepared =
        "eingelegt|eingeweicht|eingekocht|mariniert|geschnitten|gewürfelt|gehackt|gehobelt|geteilt|zerteilt|zerkleinert"
        + "|gekocht|gegart|gebraten|gebacken|geröstet|gedünstet|aufgelöst|getaucht|gewendet|verpackt|abgefüllt|konserviert";

    [GeneratedRegex(@"^(?<food>.*?\p{L}.*?)\s+(?:im|in(?:\s+(?:der|dem|den|einer|einem))?)\s+(?<medium>.*\p{L}.*)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex InMedium();

    [GeneratedRegex($@"(?:\s+(?:{Prepared}))+$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingPreparation();

    /// <summary>"in Öl eingelegte Tomaten": the medium belongs to a food that follows it.</summary>
    [GeneratedRegex($@"\b(?:{Prepared})e[nmrs]?\s+\p{{L}}", RegexOptions.CultureInvariant)]
    private static partial Regex DescribesNextFood();

    [GeneratedRegex(@"\bgrö(?:ss|ß)e\b", RegexOptions.CultureInvariant)]
    private static partial Regex SizeGrade();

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
    /// bare liquid or brine after "oder" takes over the food named before it.
    /// </summary>
    public static IReadOnlyList<string> Alternatives(IReadOnlyList<string> alternatives)
    {
        ArgumentNullException.ThrowIfNull(alternatives);
        var result = new List<string>();
        var food = string.Empty;
        foreach (var alternative in alternatives)
        {
            var medium = LeadingIn().Replace(alternative, string.Empty);
            if (food.Length > 0 && (medium.Length < alternative.Length || IsPlainLiquid(medium)))
            {
                result.Add($"{food} in {medium}");
                continue;
            }

            food = InMedium().Match(alternative) is { Success: true } line ? line.Groups["food"].Value : string.Empty;
            result.Add(alternative);
        }

        return result;
    }

    [GeneratedRegex(@"^(?:im|in(?:\s+(?:der|dem|den|einer|einem))?)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingIn();

    private static bool IsPlainLiquid(string name)
    {
        var word = LastWord(name);
        return !IsFood(name) || word.EndsWith("wasser", StringComparison.Ordinal) || word.EndsWith("öl", StringComparison.Ordinal);
    }

    private static bool IsFood(string medium) =>
        LastWord(medium) is { Length: > 0 } word && !NoFood.Contains(word) && !SizeGrade().IsMatch(medium);

    private static string LastWord(string name) =>
        name.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries).LastOrDefault(w => w.Any(char.IsLetter)) ?? string.Empty;
}
