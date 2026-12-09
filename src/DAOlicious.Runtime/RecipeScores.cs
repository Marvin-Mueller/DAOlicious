using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// The score a list row shows for the chosen party (wish 12e): Nutri-Score letter (2023 method)
/// and balanced-plate parts. <see cref="WithoutSubstitute"/> = the party picks other substitutes
/// than the default settings, so the shown score is the original's ("ohne Ersatz berechnet").
/// </summary>
public sealed record RecipeScore(char NutriScore, PlateParts Plate, bool WithoutSubstitute);

/// <summary>
/// Scores stored at ingest in <c>nutrition_json.scores</c> (ADR 0031, point 6). The runtime only
/// picks the stored variant: the default substitution when the party picks the same candidates,
/// otherwise the original. Never computes a score.
/// </summary>
public sealed record RecipeScores(RecipeScore Original, RecipeScore Default, IReadOnlyList<int?> DefaultPicks)
{
    private static readonly Dictionary<string, PlateParts> PlateNames = new(StringComparer.Ordinal)
    {
        ["vegetables"] = PlateParts.Vegetables,
        ["protein"] = PlateParts.Protein,
        ["starch"] = PlateParts.Starch,
    };

    /// <summary>The stored scores of a <c>nutrition_json</c> value; null when missing or unreadable (older rows, low coverage).</summary>
    public static RecipeScores? Parse(string? nutritionJson)
    {
        if (string.IsNullOrWhiteSpace(nutritionJson))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(nutritionJson);
            if (!doc.RootElement.TryGetProperty("scores", out var scores) || scores.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var original = Variant(scores.GetProperty("original"));
            var standard = Variant(scores.GetProperty("default"));
            IReadOnlyList<int?> picks = [.. scores.GetProperty("picks").EnumerateArray()
                .Select(p => p.ValueKind == JsonValueKind.Number ? p.GetInt32() : (int?)null)];
            return original is null || standard is null ? null : new RecipeScores(original, standard, picks);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>The variant to show for the party, picked like the ingredient list picks substitutes.</summary>
    public RecipeScore For(IReadOnlyList<FlaggedIngredientDto> flags, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(audience);
        if (flags.Count != DefaultPicks.Count)
        {
            return Original with { WithoutSubstitute = true };
        }

        var picks = flags.Select(dto => Pick(RecipeEvaluation.ToDomain(dto), audience)).ToList();
        return picks.SequenceEqual(DefaultPicks) ? Default : Original with { WithoutSubstitute = picks.Any(p => p is not null) };
    }

    private static int? Pick(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience)
    {
        if (!VerdictRule.IsProblematicForAny(flag, audience) || VerdictRule.ChooseSubstitution(flag, audience) is not { } chosen)
        {
            return null;
        }

        var index = flag.Candidates.ToList().IndexOf(chosen);
        return index < 0 ? null : index;
    }

    private static RecipeScore? Variant(JsonElement variant)
    {
        var letter = variant.GetProperty("nutri").GetString();
        if (letter is not { Length: 1 } || letter[0] is < 'A' or > 'E')
        {
            return null;
        }

        var plate = variant.GetProperty("plate").EnumerateArray()
            .Aggregate(PlateParts.None, (all, p) => p.GetString() is { } name && PlateNames.TryGetValue(name, out var part) ? all | part : all);
        return new RecipeScore(letter[0], plate, WithoutSubstitute: false);
    }
}
