using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>Reads <c>nutrition_json</c> (v1, and v2 with calcium as the ninth value; ADR 0031) into the domain's stored nutrition.</summary>
public sealed partial class SqliteRecipeQuery
{
    /// <summary>The stored nutrition, or null when absent, of an unknown version or malformed.</summary>
    internal static StoredNutrition? DeserializeNutrition(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var raw = JsonSerializer.Deserialize<NutritionJson>(json);
            return raw is not { Version: 1 or 2, Lines: { } lines }
                ? null
                : new StoredNutrition(
                raw.Coverage,
                [.. lines.Select(l => new StoredNutritionLine(
                    l.Index,
                    l.Grams,
                    Nutrients.FromArray(l.Values ?? []),
                    l.Flag,
                    l.Swaps is null ? null : [.. l.Swaps.Select(s => s is null ? null : Nutrients.FromArray(s))]))],
                raw.Skipped ?? [],
                raw.Negligible ?? []);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            // A newer or broken shape: no values rather than wrong ones.
            System.Diagnostics.Debug.WriteLine($"[DAOlicious] Error deserialising nutrition: {ex.Message}");
            return null;
        }
    }

    private sealed class NutritionJson
    {
        [JsonPropertyName("v")] public int Version { get; set; }
        [JsonPropertyName("coverage")] public decimal Coverage { get; set; }
        [JsonPropertyName("lines")] public NutritionLineJson[]? Lines { get; set; }
        [JsonPropertyName("skipped")] public int[]? Skipped { get; set; }
        [JsonPropertyName("negligible")] public int[]? Negligible { get; set; }
    }

    private sealed class NutritionLineJson
    {
        [JsonPropertyName("i")] public int Index { get; set; }
        [JsonPropertyName("g")] public decimal Grams { get; set; }
        [JsonPropertyName("n")] public decimal[]? Values { get; set; }
        [JsonPropertyName("flag")] public int? Flag { get; set; }
        [JsonPropertyName("swaps")] public decimal[]?[]? Swaps { get; set; }
    }
}
