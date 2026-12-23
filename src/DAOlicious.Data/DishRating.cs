using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// A dish line the ingest named: canonical (German) name, structural role ("Defining", "Supporting")
/// and whether it is only a likely (hidden) ingredient rather than one the menu describes.
/// </summary>
public sealed record DishLine(string CanonicalName, string Role, bool Likely = false);

/// <summary>
/// Runtime estimate of a menu dish (ADR 0033): the stored flags of the dish, plus the
/// party's own experience on its lines (<see cref="RecipeEvaluation.WithOwnExperience"/>), rated
/// by <see cref="VerdictRule"/> and narrowed by <see cref="DishEstimate"/> to "probably not" or
/// "ask". Same flags format as recipes; no knowledge-base lookup.
/// </summary>
public static class DishRating
{
    /// <summary>Estimate for a dish whose flags are stored as JSON, likely flags named by canonical name.</summary>
    /// <param name="flagsJson">The dish's flags, the same JSON as the recipes' <c>flags_json</c>.</param>
    /// <param name="likely">Canonical names of flags that only come from a likely hidden ingredient.</param>
    /// <param name="lines">The dish's lines with canonical name and role; empty for menus kept before they were stored.</param>
    /// <param name="audience">The party ("Today for"); empty = the default settings.</param>
    /// <param name="language">Language of the point names; null = German original.</param>
    /// <param name="flagsVersion">Format of the flags (<see cref="RecipeDbSchema.FlagsVersion"/>); menus are never re-rated.</param>
    public static DishEstimateResult For(
        string flagsJson,
        IReadOnlyCollection<string> likely,
        IReadOnlyList<DishLine> lines,
        IReadOnlyList<IntoleranceSettings> audience,
        ContentLanguage? language = null,
        int flagsVersion = RecipeDbSchema.FlagsVersion)
    {
        ArgumentNullException.ThrowIfNull(likely);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(audience);
        var party = audience.Count == 0 ? [IntoleranceSettings.Default] : audience;
        var ingredients = lines
            .Select(l => new RecipeIngredientDto(l.CanonicalName, l.CanonicalName, null, null, l.Role))
            .ToList();
        var stored = RecipeEvaluation.WithOwnExperience(SqliteRecipeQuery.DeserializeFlags(flagsJson, flagsVersion), ingredients, party);
        IReadOnlyList<FlaggedIngredient> flags = [.. stored.Select(RecipeEvaluation.ToDomain)];
        var assessment = VerdictRule.Evaluate(flags, party);
        // Likely = the stored likely flags plus every likely line (own experience can flag lines the
        // ingest did not), but never a name the menu itself describes: a likely ingredient must not
        // read as if the menu named it ("because of sugar" on a panna cotta).
        var described = lines.Where(l => !l.Likely).Select(l => l.CanonicalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var likelyNames = likely.Concat(lines.Where(l => l.Likely).Select(l => l.CanonicalName))
            .Where(n => !described.Contains(n))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = DishEstimate.For(assessment, f => f.CanonicalName is { } name && likelyNames.Contains(name));

        // Points carry the flag's display name in the shown language ("Tomato"), not the lower-case canonical one.
        var shown = ShownNames(stored, language);
        return result with
        {
            Points = [.. result.Points.Select(p => shown.TryGetValue(p.Name, out var display) ? p with { Name = display } : p)],
        };
    }

    /// <summary>
    /// What the diary keeps of a dish: the named foods with the loads of their stored flags
    /// (<see cref="DiaryFoods.Snapshot"/>); flags of other foods are left out.
    /// </summary>
    /// <param name="flagsJson">The dish's stored flags.</param>
    /// <param name="canonicalNames">Canonical names of the eaten foods.</param>
    public static IReadOnlyList<DiaryFood> Eaten(string flagsJson, IReadOnlyCollection<string> canonicalNames)
    {
        ArgumentNullException.ThrowIfNull(canonicalNames);
        var eaten = canonicalNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return DiaryFoods.Snapshot(
            canonicalNames,
            SqliteRecipeQuery.DeserializeFlags(flagsJson)
                .Where(f => f.CanonicalName is { } name && eaten.Contains(name))
                .Select(RecipeEvaluation.ToDomain));
    }

    /// <summary>Display name per canonical name of the stored flags, in the shown language (German original when null).</summary>
    public static IReadOnlyDictionary<string, string> ShownNames(string flagsJson, ContentLanguage? language = null) =>
        ShownNames(SqliteRecipeQuery.DeserializeFlags(flagsJson), language);

    private static Dictionary<string, string> ShownNames(IEnumerable<FlaggedIngredientDto> flags, ContentLanguage? language) =>
        flags
            .Where(f => f.CanonicalName is not null && !string.IsNullOrWhiteSpace(f.DisplayName))
            .DistinctBy(f => f.CanonicalName!.ToUpperInvariant())
            .ToDictionary(f => f.CanonicalName!, f => (language ?? ContentLanguage.Original).Pick(f.DisplayName, f.DisplayNames), StringComparer.OrdinalIgnoreCase);
}
