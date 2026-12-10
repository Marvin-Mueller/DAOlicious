using System.Reflection;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Measured histamine contents per food group (histamine-measured.json, ADR 0075). Ingest only.
/// Keys are matched against the whole folded canonical name, like the dose data (ADR 0028).
/// </summary>
public sealed class MeasuredHistamineRepository : IMeasuredHistamineLookup
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Dictionary<string, MeasuredHistamine> _foods;

    private MeasuredHistamineRepository(Dictionary<string, MeasuredHistamine> foods)
    {
        _foods = foods;
    }

    /// <summary>Number of food keys (for tests).</summary>
    public int Count => _foods.Count;

    /// <summary>All food groups (for tests).</summary>
    public IEnumerable<MeasuredHistamine> Groups => _foods.Values.Distinct();

    /// <inheritdoc />
    public MeasuredHistamine? Lookup(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return _foods.GetValueOrDefault(TraitMatcher.Fold(canonicalName));
    }

    /// <summary>The embedded data.</summary>
    public static MeasuredHistamineRepository LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.histamine-measured.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses histamine-measured.json; fail-fast on missing fields, bad numbers and duplicate keys.</summary>
    public static MeasuredHistamineRepository LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("histamine-measured.json could not be deserialised.");
        var foods = new Dictionary<string, MeasuredHistamine>(StringComparer.Ordinal);
        foreach (var food in raw.Foods ?? [])
        {
            var group = string.IsNullOrWhiteSpace(food.Group) ? throw new InvalidOperationException("Measured entry without group.") : food.Group;
            if (string.IsNullOrWhiteSpace(food.Source) || food.Samples is not > 0 || food.Mean is not >= 0
                || food.Max is not >= 0 || food.Min is not >= 0 || food.Median is < 0
                || food.Min > food.Max || food.Mean > food.Max || food.Median > food.Max
                || food.Min > food.Mean || food.Min > food.Median)
            {
                throw new InvalidOperationException($"'{group}': source, samples, mean, min and max are required, 0 <= min <= mean, median <= max.");
            }

            var measured = new MeasuredHistamine(group, food.Source, food.Samples.Value, food.Median, food.Mean.Value, food.Max.Value);
            foreach (var key in food.Keys is { Count: > 0 } k ? k : throw new InvalidOperationException($"'{group}' has no keys."))
            {
                if (!foods.TryAdd(TraitMatcher.Fold(key), measured))
                {
                    throw new InvalidOperationException($"Measured key '{key}' is listed twice.");
                }
            }
        }

        return new MeasuredHistamineRepository(foods);
    }

    private sealed class FileRaw
    {
        public List<FoodRaw>? Foods { get; set; }
    }

    private sealed class FoodRaw
    {
        public string? Group { get; set; }
        public string? Source { get; set; }
        public int? Samples { get; set; }
        public decimal? Median { get; set; }
        public decimal? Mean { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public List<string>? Keys { get; set; }
    }
}
