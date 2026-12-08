using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Runtime estimate of a menu dish (wish 14c, ADR 0033): the stored flags of the dish rated by
/// <see cref="VerdictRule"/> for the party, then narrowed by <see cref="DishEstimate"/> to
/// "probably not" or "ask". Same flags format as recipes; no knowledge-base lookup.
/// </summary>
public static class DishRating
{
    /// <summary>Estimate for a dish whose flags are stored as JSON, likely flags named by canonical name.</summary>
    /// <param name="flagsJson">The dish's flags, the same JSON as the recipes' <c>flags_json</c>.</param>
    /// <param name="likely">Canonical names of flags that only come from a likely hidden ingredient.</param>
    /// <param name="audience">The party ("Today for"); empty = the default settings.</param>
    public static DishEstimateResult For(string flagsJson, IReadOnlyCollection<string> likely, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(likely);
        ArgumentNullException.ThrowIfNull(audience);
        IReadOnlyList<FlaggedIngredient> flags = [.. SqliteRecipeQuery.DeserializeFlags(flagsJson).Select(RecipeEvaluation.ToDomain)];
        var assessment = VerdictRule.Evaluate(flags, audience.Count == 0 ? [IntoleranceSettings.Default] : audience);
        var likelyNames = likely.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = DishEstimate.For(assessment, f => f.CanonicalName is { } name && likelyNames.Contains(name));

        // Points carry the flag's display name ("Tomate"), not the lower-case canonical one.
        var shown = flags
            .Where(f => f.CanonicalName is not null && !string.IsNullOrWhiteSpace(f.DisplayName))
            .DistinctBy(f => f.CanonicalName!.ToUpperInvariant())
            .ToDictionary(f => f.CanonicalName!, f => f.DisplayName, StringComparer.OrdinalIgnoreCase);
        return result with
        {
            Points = [.. result.Points.Select(p => shown.TryGetValue(p.Name, out var display) ? p with { Name = display } : p)],
        };
    }
}
