using System.Globalization;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Month masks stored at ingest in <c>season_json</c> for one region (ADR 0039). The runtime
/// only tests a bit of the household's month; no calendar, no lookup.
/// </summary>
/// <param name="Recipe">Months in which all seasonal defining lines are fresh; null = neutral (no mark).</param>
/// <param name="Lines">Masks of the seasonal lines by line index.</param>
public sealed record RecipeSeason(int? Recipe, IReadOnlyDictionary<int, int> Lines)
{
    /// <summary>The only region until a second calendar exists (ADR 0039, point 4).</summary>
    public const string Region = "CH";

    /// <summary>Whether the recipe is in season in the month (1 to 12); neutral recipes never are.</summary>
    public bool InSeason(int month) => Recipe is { } mask && SeasonMask.Has(mask, month);

    /// <summary>Whether the line at <paramref name="index"/> is fresh in the month.</summary>
    public bool LineInSeason(int index, int month) => Lines.TryGetValue(index, out var mask) && SeasonMask.Has(mask, month);

    /// <summary>The region's masks of a <c>season_json</c> value; null when missing or unreadable (older rows).</summary>
    public static RecipeSeason? Parse(string? seasonJson, string region = Region)
    {
        if (string.IsNullOrWhiteSpace(seasonJson))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(seasonJson);
            if (!doc.RootElement.TryGetProperty(region, out var entry) || entry.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            int? recipe = entry.TryGetProperty("recipe", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetInt32() : null;
            var lines = new Dictionary<int, int>();
            if (entry.TryGetProperty("lines", out var l) && l.ValueKind == JsonValueKind.Object)
            {
                foreach (var line in l.EnumerateObject())
                {
                    lines[int.Parse(line.Name, CultureInfo.InvariantCulture)] = line.Value.GetInt32();
                }
            }

            return new RecipeSeason(recipe, lines);
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException or OverflowException)
        {
            return null;
        }
    }
}
