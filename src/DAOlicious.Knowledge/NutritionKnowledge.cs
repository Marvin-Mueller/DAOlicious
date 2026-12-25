using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>When a mapped ingredient is listed as negligible instead of counted.</summary>
public enum NutritionNegligible
{
    /// <summary>Always counted when grams are known.</summary>
    Never = 0,

    /// <summary>Negligible only without an amount ("Salz nach Geschmack").</summary>
    WithoutAmount = 1,

    /// <summary>Always negligible (pepper, water).</summary>
    Always = 2,
}

/// <summary>One curated entry of nutrition-foods.json.</summary>
public sealed record NutritionFoodEntry(
    string Key,
    bool Suffix,
    string? Food,
    IReadOnlyDictionary<string, decimal> Units,
    decimal Density,
    NutritionNegligible Negligible)
{
    /// <summary>
    /// Keys of the entries that count for a unit instead of this one: a spoon of "Gemüsebrühe" is
    /// powder, a litre is the ready broth.
    /// </summary>
    public IReadOnlyDictionary<string, string> UnitFoods { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// Food composition table plus the curated ingredient mapping (ADR 0031). Ingest only: the
/// runtime never reads it. Pure lookups after loading; deterministic.
/// </summary>
public sealed partial class NutritionKnowledge
{
    /// <summary>Millilitres per volume unit (grams through the food's density).</summary>
    private static readonly Dictionary<string, decimal> VolumeUnits = new(StringComparer.Ordinal)
    {
        ["ml"] = 1m,
        ["cl"] = 10m,
        ["dl"] = 100m,
        ["l"] = 1000m,
        ["liter"] = 1000m,
        ["el"] = 15m,
        ["tl"] = 5m,
    };

    /// <summary>Grams per mass unit.</summary>
    private static readonly Dictionary<string, decimal> MassUnits = new(StringComparer.Ordinal)
    {
        ["g"] = 1m,
        ["gramm"] = 1m,
        ["kg"] = 1000m,
    };

    /// <summary>Units that always make a line negligible (a pinch).</summary>
    private static readonly HashSet<string> PinchUnits = [with(StringComparer.Ordinal), "prise", "prisen", "msp", "messerspitze"];

    /// <summary>Spellings of a bare count.</summary>
    private static readonly HashSet<string> CountUnits = [with(StringComparer.Ordinal), "", "stueck", "stk", "stk."];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Dictionary<string, Nutrients> _foods;
    private readonly Dictionary<string, FoodGroup> _groups;

    private NutritionKnowledge(
        Dictionary<string, Nutrients> foods, Dictionary<string, FoodGroup> groups, IReadOnlyList<NutritionFoodEntry> entries, string source)
    {
        _foods = foods;
        _groups = groups;
        Entries = entries;
        Source = source;
    }

    /// <summary>Name of the food table ("demo" for the excerpt).</summary>
    public string Source { get; }

    /// <summary>All mapping entries (for tests).</summary>
    public IReadOnlyList<NutritionFoodEntry> Entries { get; }

    /// <summary>Ids of the foods in the table (for tests).</summary>
    public IReadOnlyCollection<string> FoodIds => _foods.Keys;

    /// <summary>
    /// The food table at <paramref name="tablePath"/>; null without a path, so no nutrition is
    /// stored (production never falls back to the demo excerpt). A path that was given but does
    /// not exist is an error, not a silent "no values".
    /// </summary>
    public static NutritionKnowledge? Load(string? tablePath) =>
        // File.ReadAllText throws FileNotFoundException for a given but missing path.
        tablePath is null ? null : FromJson(File.ReadAllText(tablePath), ReadEmbedded("nutrition-foods.json"));

    /// <summary>The embedded demo excerpt with the embedded mapping (tests, demo seed).</summary>
    public static NutritionKnowledge LoadDemo() => FromJson(ReadEmbedded("nutrition-demo.json"), ReadEmbedded("nutrition-foods.json"));

    /// <summary>Builds from JSON strings; throws on malformed data (fail fast at ingest).</summary>
    public static NutritionKnowledge FromJson(string tableJson, string mappingJson)
    {
        var table = JsonSerializer.Deserialize<TableDto>(tableJson, JsonOptions)
            ?? throw new InvalidOperationException("Nutrition table is empty.");
        var foods = new Dictionary<string, Nutrients>(StringComparer.Ordinal);
        var groups = new Dictionary<string, FoodGroup>(StringComparer.Ordinal);
        foreach (var food in table.Foods)
        {
            foods[food.Id] = Nutrients.FromArray(food.N);
            groups[food.Id] = ParseGroup(food.Group, food.Id);
        }

        var mapping = JsonSerializer.Deserialize<MappingDto>(mappingJson, JsonOptions)
            ?? throw new InvalidOperationException("Nutrition mapping is empty.");
        var entries = mapping.Entries.Select(e => new NutritionFoodEntry(
            Normalize(e.Key),
            e.Mode switch
            {
                "word" => false,
                "suffix" => true,
                _ => throw new InvalidOperationException($"Unknown mode '{e.Mode}' for '{e.Key}'."),
            },
            e.Food,
            e.Units?.ToDictionary(u => Normalize(u.Key), u => u.Value, StringComparer.Ordinal) ?? [],
            e.Density ?? 1m,
            e.Negligible switch
            {
                null => NutritionNegligible.Never,
                "without-amount" => NutritionNegligible.WithoutAmount,
                "always" => NutritionNegligible.Always,
                _ => throw new InvalidOperationException($"Unknown negligible '{e.Negligible}' for '{e.Key}'."),
            })
        {
            UnitFoods = e.UnitFoods?.ToDictionary(u => Normalize(u.Key), u => Normalize(u.Value), StringComparer.Ordinal) ?? [],
        }).ToList();
        foreach (var (food, group) in mapping.Entries.Where(e => e is { Food: not null, Group: not null }).Select(e => (e.Food!, e.Group)))
        {
            groups[food] = ParseGroup(group, food);
        }

        return new NutritionKnowledge(foods, groups, entries, table.Source ?? "unknown");
    }

    /// <summary>
    /// The mapping entry for an ingredient name, or null (not counted). The parser keeps
    /// plurals ("nudeln", "kirschtomaten"), so the name is also tried without a plural ending;
    /// the longest key over all forms wins. An entry without a food is a counter-entry
    /// ("mandelmehl"): it wins over a shorter compound head and leaves the line not counted.
    /// A multi-word name that matches nothing as a whole is tried by its last word when every
    /// word before it looks like an adjective ("weiche butter", "rote zwiebeln"); a
    /// counter-entry for the whole name ("gekochter reis") keeps a different food out, and so do
    /// adjectives that make another food of it ("getrocknete aprikosen"). A portion in front of the
    /// food ("dünne scheiben baguette") is no part of its name; <see cref="Grams(NutritionFoodEntry, NutritionInputLine)"/> converts it.
    /// </summary>
    public NutritionFoodEntry? Match(string canonicalName)
    {
        var normalized = Normalize(canonicalName);
        if (Longest(normalized) is { } asWritten)
        {
            return asWritten;
        }

        var name = NutritionPortions.WithoutPortion(normalized);
        if (Longest(name) is { } whole)
        {
            return whole;
        }

        if (NutritionStates.ReadFront(name) is var (state, rest))
        {
            // Nobody can tell whether "200 g eingeweichte Kichererbsen" were weighed before or after soaking.
            var own = state == NutritionState.Soaked ? null : EntryFor(state, rest);
            return own
                ?? (Match(rest) is { } plain && !NutritionStates.ChangesValues(state, plain, Group(plain.Food), counted: false) ? plain : null);
        }

        var entry = AdjectiveHead(name) is { } head ? Longest(head) : null;
        return entry is { Negligible: not NutritionNegligible.Always } && MakesAnotherFood(name) ? null : entry;
    }

    /// <summary>
    /// Beginnings of adjectives that change the values a lot: dried apricots have five times the
    /// energy of fresh ones, vegan mince is no meat. Such a name needs its own entry.
    /// </summary>
    private static readonly string[] ChangingAdjectives =
        ["getrocknet", "gedoerrt", "gekocht", "gegart", "geraeuchert", "eingelegt", "kandiert", "vegan", "vegetarisch", "pflanzlich", "fettarm", "fettreduziert", "entrahmt"];

    private static bool MakesAnotherFood(string name) =>
        name.Split(' ').Any(w => ChangingAdjectives.Any(a => w.StartsWith(a, StringComparison.Ordinal)));

    /// <summary>Adjective endings of German attributive adjectives ("weich-e", "gerieben-er").</summary>
    internal static readonly string[] AdjectiveEndings = ["e", "er", "es", "en", "em"];

    /// <summary>
    /// The last word of a name whose other words all look like inflected adjectives, or null.
    /// "salz und pfeffer" has "und" before the last word, so it stays whole.
    /// </summary>
    private static string? AdjectiveHead(string name)
    {
        var words = name.Split(' ');
        return words.Length > 1
            && words[..^1].All(NutritionPortions.LooksLikeAdjective)
                ? words[^1]
                : null;
    }

    private NutritionFoodEntry? Longest(string name)
    {
        NutritionFoodEntry? best = null;
        foreach (var form in Forms(name))
        {
            foreach (var entry in Entries)
            {
                if (Hits(form, entry) && (best is null || entry.Key.Length > best.Key.Length))
                {
                    best = entry;
                }
            }
        }

        return best;
    }

    /// <summary>Plural endings tried after the name itself ("-en", "-n", "-s", "-e").</summary>
    private static readonly string[] PluralEndings = ["en", "n", "s", "e"];

    private static IEnumerable<string> Forms(string name)
    {
        if (name.Length == 0)
        {
            yield break;
        }

        yield return name;
        foreach (var ending in PluralEndings)
        {
            if (name.Length > ending.Length + 2 && name.EndsWith(ending, StringComparison.Ordinal))
            {
                yield return name[..^ending.Length];
            }
        }
    }

    /// <summary>A compound is one word: "reife kirschtomaten" is matched by its last word, not as a tomato.</summary>
    private static bool Hits(string name, NutritionFoodEntry entry) =>
        name == entry.Key
        || (entry.Suffix && name.Length > entry.Key.Length && !name.Contains(' ', StringComparison.Ordinal) && name.EndsWith(entry.Key, StringComparison.Ordinal)
            && (char.IsLetter(name[name.Length - entry.Key.Length - 1]) || name[name.Length - entry.Key.Length - 1] == '-'));

    /// <summary>Values per 100 g of a food id, or null when the table lacks it.</summary>
    public Nutrients? Food(string? foodId) =>
        foodId is not null && _foods.TryGetValue(foodId, out var n) ? n : null;

    /// <summary>Food group of a food id (for the scores); <see cref="FoodGroup.Other"/> when unknown.</summary>
    public FoodGroup Group(string? foodId) =>
        foodId is not null && _groups.TryGetValue(foodId, out var g) ? g : FoodGroup.Other;

    /// <summary>
    /// Group names ("vegetable", "red-meat", …) of the mapping, which win, or of the table (the BLS
    /// table has none); a missing group is <see cref="FoodGroup.Other"/>, an unknown one an error.
    /// </summary>
    private static FoodGroup ParseGroup(string? name, string foodId)
    {
        var known = Enum.TryParse<FoodGroup>((name ?? nameof(FoodGroup.Other)).Replace("-", "", StringComparison.Ordinal), ignoreCase: true, out var group)
            && Enum.IsDefined(group);
        return known ? group : throw new InvalidOperationException($"Unknown food group '{name}' for '{foodId}'.");
    }

    /// <summary>true when the unit is a pinch (always negligible).</summary>
    public static bool IsPinch(string? unit) => PinchUnits.Contains(Normalize(unit ?? string.Empty));

    /// <summary>Grams of a line with this entry, or null when the amount or unit cannot be converted.</summary>
    public static decimal? Grams(NutritionFoodEntry entry, decimal? amount, string? unit)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return amount is > 0m && GramsPerUnit(entry, Normalize(unit ?? string.Empty)) is { } perUnit
            ? amount * perUnit
            : null;
    }

    /// <summary>Grams of one unit of this food: mass, volume through the density, the food's own units, a bare count.</summary>
    private static decimal? GramsPerUnit(NutritionFoodEntry entry, string unit) =>
        Value(MassUnits, unit)
        ?? (Value(VolumeUnits, unit) * entry.Density)
        ?? Value(entry.Units, unit)
        ?? (CountUnits.Contains(unit) ? Value(entry.Units, string.Empty) : null);

    private static decimal? Value(IReadOnlyDictionary<string, decimal> map, string key) =>
        map.TryGetValue(key, out var value) ? value : null;

    /// <summary>Labels in front of a food that leave its values as they are ("Bio-Zitrone", "TK-Erbsen").</summary>
    private static readonly string[] Labels = ["bio", "tk"];

    /// <summary>
    /// Lower case, umlauts as ae/oe/ue, ß as ss, accents dropped, the word "laktosefrei…"
    /// and the labels "bio" and "tk" (frozen) dropped (same values as the normal product), single spaces.
    /// </summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Trim().ToUpperInvariant())
        {
            _ = c switch
            {
                'Ä' => builder.Append("ae"),
                'Ö' => builder.Append("oe"),
                'Ü' => builder.Append("ue"),
                'ß' or 'ẞ' => builder.Append("ss"),
                'É' or 'È' or 'Ê' => builder.Append('e'),
                'À' or 'Â' => builder.Append('a'),
                'Î' or 'Ï' => builder.Append('i'),
                'Ô' => builder.Append('o'),
                'Û' => builder.Append('u'),
                'Ç' => builder.Append('c'),
                _ => builder.Append(char.ToLowerInvariant(c)),
            };
        }

        var words = builder.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => Labels.FirstOrDefault(l => w.StartsWith(l + "-", StringComparison.Ordinal)) is { } label ? w[(label.Length + 1)..] : w)
            .Where(w => !w.StartsWith("laktosefrei", StringComparison.Ordinal) && !Labels.Contains(w, StringComparer.Ordinal));
        return string.Join(' ', words);
    }

    private static string ReadEmbedded(string file)
    {
        var resourceName = $"DAOlicious.Knowledge.data.{file}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed record TableDto(string? Source, IReadOnlyList<FoodDto> Foods);

    private sealed record FoodDto(string Id, string Name, IReadOnlyList<decimal> N, string? Group = null);

    private sealed record MappingDto(IReadOnlyList<EntryDto> Entries);

    private sealed record EntryDto(
        string Key,
        string Mode,
        string? Food,
        string? Group,
        IReadOnlyDictionary<string, decimal>? Units,
        decimal? Density,
        [property: JsonPropertyName("negligible")] string? Negligible,
        IReadOnlyDictionary<string, string>? UnitFoods = null);
}
