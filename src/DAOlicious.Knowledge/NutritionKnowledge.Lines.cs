namespace DAOlicious.Knowledge;

/// <content>
/// Food and grams of a whole ingredient line (ADR 0031): what the parser leaves out of name and
/// unit is read from the line as written, or the line stays uncounted.
/// </content>
public sealed partial class NutritionKnowledge
{
    /// <summary>More spoons of broth than this are the ready broth of a dressing, or nobody can tell.</summary>
    private const decimal MaxSpoonsOfPowder = 3m;

    private static readonly string[] InflectedEndings = ["e", "er", "es", ""];

    /// <summary>Fronts of a compound that name a small variety of the food ("Mini-Mozzarella").</summary>
    private static readonly string[] SmallVarieties = ["mini", "baby", "snack", "cherry", "cocktail"];

    /// <summary>Beginnings of names that already hold the state the line repeats ("räucherlachs").</summary>
    private static readonly string[] NamedStates = ["getrocknet", "trocken", "doerr", "gekocht", "raeucher", "geraeuchert", "essig", "gewuerz", "eingelegt",
         "fettarm", "entrahmt", "mager", "buttermilch", "skyr", "rosine", "sultanine", "korinthe"];

    private static readonly HashSet<string> SpoonUnits = [with(StringComparer.Ordinal), "el", "tl"];

    private static readonly HashSet<string> Citrus = [with(StringComparer.Ordinal), "zitrone", "limette", "orange"];

    /// <summary>The mapping entry for a line, or null (not counted) when its wording makes another food of it.</summary>
    public NutritionFoodEntry? Match(NutritionInputLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (Match(line.CanonicalName) is not { } entry || entry.Negligible == NutritionNegligible.Always || line.Raw is not { } raw)
        {
            return ForUnit(Match(line.CanonicalName), line);
        }

        if (Citrus.Contains(entry.Key) && NutritionStates.IsZestOnly(raw))
        {
            return entry with { Negligible = NutritionNegligible.Always };
        }

        var name = NutritionPortions.WithoutPortion(Normalize(line.CanonicalName));
        return IsCount(line.Unit) && CountsSomethingElse(entry, name, raw)
            ? null
            : ForUnit(InState(entry, name, line, raw), line);
    }

    /// <summary>The entry that counts for the unit of the line (<see cref="NutritionFoodEntry.UnitFoods"/>), or null.</summary>
    public NutritionFoodEntry? ForUnit(NutritionFoodEntry? entry, NutritionInputLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var unit = Normalize(line.Unit ?? string.Empty);
        var key = entry?.UnitFoods.GetValueOrDefault(unit);
        var concentrate = key is null || (SpoonUnits.Contains(unit) && line.Amount > MaxSpoonsOfPowder) ? null : Longest(key);
        return key is null ? entry : concentrate;
    }

    /// <summary>true for a food another entry counts as by a unit: broth powder and cubes.</summary>
    public bool IsUnitFood(NutritionFoodEntry? entry) =>
        entry?.Food is { } food && Entries.SelectMany(e => e.UnitFoods.Values).Distinct(StringComparer.Ordinal).Any(key => Longest(key)?.Food == food);

    /// <summary>Grams of a line with this entry, or null when the amount or unit cannot be converted.</summary>
    public static decimal? Grams(NutritionFoodEntry entry, NutritionInputLine line)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(line);
        var text = line.Raw ?? line.CanonicalName;
        var unit = Normalize(line.Unit ?? string.Empty);
        if (unit.Length == 0 && NutritionPortions.Read(text) is { } portion)
        {
            return portion.Unit switch
            {
                null => Grams(entry, line.Amount * portion.Factor, null),
                { } noun when NutritionPortions.IsUnusualPack(text, noun) => null,
                { } noun => GramsOfPortion(entry, line.Amount * portion.Factor, noun),
            };
        }

        var isPiece = CountUnits.Contains(unit) && NutritionPortions.IsPieceOfAFood(text);
        var grams = isPiece ? GramsOfPortion(entry, line.Amount, "stueck") : Grams(entry, line.Amount, unit);
        return NutritionPortions.IsUnusualPack(text, unit) ? null : grams;
    }

    /// <summary>A piece of a food weighs what the entry says for "stueck", never the whole food.</summary>
    private static decimal? GramsOfPortion(NutritionFoodEntry entry, decimal? amount, string unit) =>
        CountUnits.Contains(unit) && !entry.Units.ContainsKey(unit) ? null : Grams(entry, amount, unit);

    private static bool IsCount(string? unit) => CountUnits.Contains(Normalize(unit ?? string.Empty));

    /// <summary>
    /// A small variety that only matches the head of its name has not the weight of the big one, and
    /// a noun nobody knows in front of the food is no adjective.
    /// </summary>
    private bool CountsSomethingElse(NutritionFoodEntry entry, string name, string raw) =>
        (name != entry.Key && !IsSmall(entry.Key) && IsSmall(name.Split(' ')[^1]))
        || (Longest(name) is null && NutritionPortions.HasUnknownNoun(raw, name.Split(' ')[..^1]));

    private static bool IsSmall(string name) => SmallVarieties.Any(v => name.StartsWith(v, StringComparison.Ordinal));

    /// <summary>
    /// The entry of the state behind the food ("Aprikosen, getrocknet" -> "getrocknete aprikose"),
    /// the plain one when the state changes little, or null.
    /// </summary>
    private NutritionFoodEntry? InState(NutritionFoodEntry entry, string name, NutritionInputLine line, string raw)
    {
        if (NamedStates.Any(s => name.StartsWith(s, StringComparison.Ordinal)))
        {
            return entry;
        }

        foreach (var state in NutritionStates.Read(raw))
        {
            if (EntryFor(state, name) is { } own)
            {
                return own;
            }

            if (NutritionStates.ChangesValues(state, entry, Group(entry.Food), IsCount(line.Unit)))
            {
                return null;
            }
        }

        return entry;
    }

    /// <summary>An entry of its own for the food in this state; a compound head ("kirschtomate") names none.</summary>
    private NutritionFoodEntry? EntryFor(NutritionState state, string name) =>
        NutritionStates.AdjectiveOf(state) is not { } adjective
            ? null
            : InflectedEndings
                .Select(ending => Longest($"{adjective}{ending} {name}"))
                .FirstOrDefault(e => e?.Key.StartsWith(adjective, StringComparison.Ordinal) == true);
}
