using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Thresholds and content data for "small amounts are fine" (trait-doses.json, ADR 0028).
/// Ingest only. Keys are matched against the whole folded canonical name.
/// </summary>
public sealed class TraitDoseRepository : ITraitDoseLookup
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Dictionary<string, DoseContent> _foods;

    private TraitDoseRepository(IReadOnlyDictionary<FoodTraits, decimal> thresholds, Dictionary<string, DoseContent> foods)
    {
        Thresholds = thresholds;
        _foods = foods;
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<FoodTraits, decimal> Thresholds { get; }

    /// <summary>Number of food keys (for tests).</summary>
    public int Count => _foods.Count;

    /// <inheritdoc />
    public DoseContent? Lookup(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return _foods.GetValueOrDefault(TraitMatcher.Fold(canonicalName));
    }

    /// <summary>The embedded data.</summary>
    public static TraitDoseRepository LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.trait-doses.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses trait-doses.json; fail-fast on unknown traits, traits that are not dosable and bad numbers.</summary>
    public static TraitDoseRepository LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("trait-doses.json could not be deserialised.");
        var thresholds = Traits(raw.Thresholds, "thresholds");
        var foods = new Dictionary<string, DoseContent>(StringComparer.Ordinal);
        foreach (var food in raw.Foods ?? [])
        {
            var keys = food.Keys is { Count: > 0 } k ? k : throw new InvalidOperationException("Dose entry without keys.");
            var contents = Traits(food.Contents, keys[0]);
            if (contents.Keys.FirstOrDefault(t => !thresholds.ContainsKey(t)) is var missing && missing != FoodTraits.None)
            {
                throw new InvalidOperationException($"'{keys[0]}' has content for {missing}, which has no threshold.");
            }

            var units = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            foreach (var (unit, grams) in food.Units ?? [])
            {
                units[unit.Trim()] = grams > 0 ? grams : throw new InvalidOperationException($"'{keys[0]}': grams per '{unit}' must be positive.");
            }

            var content = new DoseContent(contents, units);
            foreach (var key in keys)
            {
                if (!foods.TryAdd(TraitMatcher.Fold(key), content))
                {
                    throw new InvalidOperationException($"Dose key '{key}' is listed twice.");
                }
            }
        }

        return new TraitDoseRepository(thresholds, foods);
    }

    private static Dictionary<FoodTraits, decimal> Traits(Dictionary<string, decimal>? values, string where)
    {
        var result = new Dictionary<FoodTraits, decimal>();
        foreach (var (name, value) in values ?? [])
        {
            var trait = TraitMatcher.ParseTraits([name], where);
            if ((trait & TraitDoseRule.Dosable) != trait || value <= 0)
            {
                throw new InvalidOperationException($"'{where}': {name} = {value} is not a dosable trait with a positive value.");
            }

            result[trait] = value;
        }

        return result;
    }

    private sealed record FileRaw(
        [property: JsonPropertyName("thresholds")] Dictionary<string, decimal>? Thresholds,
        [property: JsonPropertyName("foods")] List<FoodRaw>? Foods);

    private sealed record FoodRaw(
        [property: JsonPropertyName("keys")] List<string>? Keys,
        [property: JsonPropertyName("source")] string? Source,
        [property: JsonPropertyName("contents")] Dictionary<string, decimal>? Contents,
        [property: JsonPropertyName("units")] Dictionary<string, decimal>? Units);
}
