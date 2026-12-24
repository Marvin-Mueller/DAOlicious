using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Thresholds and content data for "small amounts are fine" (trait-doses.json, ADR 0028).
/// Ingest only. Keys are matched against the whole folded canonical name. A raw line that
/// marks a dried or candied form never takes the fresh entry (see <see cref="Lookup(string, string)"/>).
/// </summary>
public sealed class TraitDoseRepository : ITraitDoseLookup
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Unit only powders have a weight for (a pinch of a liquid or a fruit is no measure).</summary>
    private const string PinchUnit = "prise";

    /// <summary>Prefix of the key a dried form of a canonical name is stored under.</summary>
    private const string DriedPrefix = "getrocknete ";

    private readonly Dictionary<string, DoseContent> _foods;
    private readonly IReadOnlyList<string> _driedMarkers;
    private readonly IReadOnlyList<string> _candiedMarkers;

    private TraitDoseRepository(
        IReadOnlyDictionary<FoodTraits, decimal> thresholds,
        Dictionary<string, DoseContent> foods,
        IReadOnlyList<string> driedMarkers,
        IReadOnlyList<string> candiedMarkers)
    {
        Thresholds = thresholds;
        _foods = foods;
        _driedMarkers = driedMarkers;
        _candiedMarkers = candiedMarkers;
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

    /// <summary>
    /// The ingest strips qualifiers ("Aprikosen, getrocknet" becomes "aprikose"), so a raw line
    /// that marks a dried, ground or candied form must not take the fresh value: it takes the entry
    /// "getrocknete &lt;name&gt;" when there is one, otherwise none (unknown, always counts).
    /// A canonical name that already names the dried form ("trockenaprikosen") is used as it is.
    /// So is a powder: "Zwiebelpulver (getrocknet)" is no drier than "Zwiebelpulver".
    /// A candied form has no value at all, and neither has a line that leaves its amount open
    /// (<see cref="WrittenAmount"/>).
    /// </summary>
    public DoseContent? Lookup(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(rawText);
        var key = TraitMatcher.Fold(canonicalName);
        var food = _foods.GetValueOrDefault(key);
        if (WrittenAmount.IsOpen(canonicalName, rawText, food))
        {
            return null;
        }

        var raw = TraitMatcher.Fold(rawText);
        var isDryItself = HasMarker(key, _driedMarkers) || food?.GramsPerUnit.ContainsKey(PinchUnit) == true;
        return (HasMarker(raw, _candiedMarkers), HasMarker(raw, _driedMarkers) && !isDryItself) switch
        {
            (true, _) => null,
            (_, true) => _foods.GetValueOrDefault(DriedPrefix + key),
            _ => food,
        };
    }

    private static bool HasMarker(string folded, IReadOnlyList<string> markers) =>
        folded.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(word => markers.Any(marker => word.StartsWith(marker, StringComparison.Ordinal)));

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

        return new TraitDoseRepository(thresholds, foods, Markers(raw.DriedMarkers), Markers(raw.CandiedMarkers));
    }

    private static List<string> Markers(List<string>? markers) =>
        [.. (markers ?? []).Select(TraitMatcher.Fold).Where(m => m.Length > 0)];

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
        [property: JsonPropertyName("foods")] List<FoodRaw>? Foods,
        [property: JsonPropertyName("driedMarkers")] List<string>? DriedMarkers = null,
        [property: JsonPropertyName("candiedMarkers")] List<string>? CandiedMarkers = null);

    private sealed record FoodRaw(
        [property: JsonPropertyName("keys")] List<string>? Keys,
        [property: JsonPropertyName("source")] string? Source,
        [property: JsonPropertyName("contents")] Dictionary<string, decimal>? Contents,
        [property: JsonPropertyName("units")] Dictionary<string, decimal>? Units);
}
