using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Runtime path: "check an ingredient" over what ingest already stored. Looks up an
/// ingredient in the recipes of the DB (stored flags and canonical names); no knowledge-base
/// lookup, no scoring, no network.
/// </summary>
public interface IIngredientCatalog
{
    /// <summary>
    /// The ingredient that best matches the typed text, or null when no recipe contains one
    /// (or the text is shorter than <see cref="IngredientCatalog.MinQueryLength"/>).
    /// </summary>
    /// <param name="query">Text as typed, e.g. "Sahne".</param>
    /// <param name="language">Language for the shown names; null = German original.</param>
    IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null);
}

/// <summary>
/// One ingredient as the recipes in the DB know it.
/// </summary>
/// <param name="CanonicalName">Canonical (German) name, the key of the person's own lists.</param>
/// <param name="DisplayName">Name to show, in the chosen language when stored.</param>
/// <param name="Flag">
/// Stored flag of the ingredient (load, substitutes), or null when ingest never flagged it:
/// then it carries no known load on the list.
/// </param>
/// <param name="RecipeCount">In how many recipes it appears.</param>
public sealed record IngredientInfo(string CanonicalName, string DisplayName, FlaggedIngredientDto? Flag, int RecipeCount);

/// <summary>What one person should know about an ingredient.</summary>
/// <param name="Verdict">
/// Green = fine, Yellow = with the substitute (or label check), Red = no substitute known.
/// The structural role belongs to a recipe line, so it plays no part here: in a recipe a
/// "Red" ingredient may still only make it Yellow when it can be left out.
/// </param>
/// <param name="Substitution">Substitute that solves it for this person, or null.</param>
/// <param name="Concerns">Why it is a problem (null when fine).</param>
/// <param name="OwnExperience">
/// The person's own list decides: fine although the list advises against it, or a problem
/// although the list calls it fine.
/// </param>
/// <param name="Flag">The flag the advice is based on (an empty one when ingest never flagged the ingredient).</param>
public sealed record IngredientAdvice(Verdict Verdict, SubstitutionDto? Substitution, Concerns? Concerns, bool OwnExperience, FlaggedIngredientDto Flag);

/// <summary>Pure building blocks of the ingredient check (index, matching, advice per person).</summary>
public static class IngredientCatalog
{
    /// <summary>Shorter text is not looked up (every recipe search would match something).</summary>
    public const int MinQueryLength = 3;

    /// <summary>
    /// Collects the ingredients of all recipes: canonical name → stored flag (the richest one)
    /// and number of recipes. Flags without a canonical name (older rows) count under their
    /// display name.
    /// </summary>
    public static IReadOnlyList<IngredientInfo> Build(
        IEnumerable<(IReadOnlyList<FlaggedIngredientDto> Flags, IReadOnlyList<RecipeIngredientDto> Ingredients)> recipes)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var flags = new Dictionary<string, FlaggedIngredientDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var (recipeFlags, ingredients) in recipes)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var flag in recipeFlags)
            {
                var key = Key(flag.CanonicalName ?? flag.DisplayName);
                if (key.Length == 0)
                {
                    continue;
                }

                _ = names.Add(key);
                if (!flags.TryGetValue(key, out var known) || Richness(flag) > Richness(known))
                {
                    flags[key] = flag;
                }
            }

            foreach (var line in ingredients)
            {
                if (Key(line.CanonicalName) is { Length: > 0 } key)
                {
                    _ = names.Add(key);
                }
            }

            foreach (var name in names)
            {
                counts[name] = counts.GetValueOrDefault(name) + 1;
            }
        }

        return [.. counts
            .Select(c => new IngredientInfo(c.Key, DisplayOf(c.Key, flags.GetValueOrDefault(c.Key)), flags.GetValueOrDefault(c.Key), c.Value))
            .OrderBy(i => i.CanonicalName, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Best match for the typed text: the same name (canonical or a stored translation), else a
    /// name that starts with the text or that the text starts with ("Tomaten" → "tomate"); among
    /// several, the one in most recipes, then the shorter one. Null below
    /// <see cref="MinQueryLength"/> characters or without a match.
    /// </summary>
    public static IngredientInfo? Find(IReadOnlyList<IngredientInfo> index, string? query, ContentLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(index);
        var typed = Key(query);
        if (typed.Length < MinQueryLength)
        {
            return null;
        }

        var match = index.FirstOrDefault(i => Names(i).Any(n => n == typed))
            ?? index
                .Where(i => i.CanonicalName.StartsWith(typed, StringComparison.Ordinal)
                    || (i.CanonicalName.Length >= MinQueryLength && typed.StartsWith(i.CanonicalName, StringComparison.Ordinal)
                        && typed.Length - i.CanonicalName.Length <= 2))
                .OrderByDescending(i => i.RecipeCount)
                .ThenBy(i => i.CanonicalName.Length)
                .ThenBy(i => i.CanonicalName, StringComparer.Ordinal)
                .FirstOrDefault();
        return match is null ? null : Localize(match, language ?? ContentLanguage.Original);
    }

    /// <summary>
    /// What the ingredient means for one person, with the same rules as a recipe line
    /// (<see cref="VerdictRule"/>): own experience first, then the list; the substitute is the
    /// one the recipe page would choose for this person.
    /// </summary>
    public static IngredientAdvice AdviceFor(IngredientInfo ingredient, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(ingredient);
        ArgumentNullException.ThrowIfNull(settings);
        IReadOnlyList<IntoleranceSettings> audience = [settings];
        var flag = (ingredient.Flag ?? Unflagged(ingredient)) with { CanonicalName = ingredient.CanonicalName };
        var domain = RecipeEvaluation.ToDomain(flag);
        if (!VerdictRule.IsProblematic(domain, settings))
        {
            return new IngredientAdvice(Verdict.Green, null, null, VerdictRule.IsLiftedByOwnExperience(domain, audience), flag);
        }

        var substitution = RecipeEvaluation.ChosenSubstitution(flag, audience);
        var concerns = VerdictRule.ConcernsFor(domain, audience);
        var ownOnly = concerns.Personal && !VerdictRule.IsProblematic(domain.Load, settings);
        return new IngredientAdvice(substitution is null ? Verdict.Red : Verdict.Yellow, substitution, concerns, ownOnly, flag);
    }

    private static IngredientInfo Localize(IngredientInfo info, ContentLanguage language)
    {
        if (language.IsOriginal || info.Flag is null)
        {
            return info;
        }

        var flag = RecipeTranslations.Localize(info.Flag, language);
        return info with { Flag = flag, DisplayName = string.IsNullOrWhiteSpace(flag.DisplayName) ? info.DisplayName : flag.DisplayName };
    }

    /// <summary>A recipe line ingest did not flag: nothing on the list, only the person's own experience counts.</summary>
    private static FlaggedIngredientDto Unflagged(IngredientInfo info) => new(
        info.DisplayName, "Supporting", nameof(ToleranceClass.WellTolerated), [], false, nameof(LactoseLoad.None), null);

    private static IEnumerable<string> Names(IngredientInfo info) =>
        [info.CanonicalName, Key(info.Flag?.DisplayName), .. (info.Flag?.DisplayNames?.Values ?? []).Select(Key)];

    /// <summary>Newer flags carry more (traits, all candidates, translations): keep the most complete one.</summary>
    private static int Richness(FlaggedIngredientDto flag) =>
        (flag.CanonicalName is null ? 0 : 4) + (flag.Alternatives?.Count ?? 0) + (flag.DisplayNames is null ? 0 : 1);

    private static string DisplayOf(string key, FlaggedIngredientDto? flag) =>
        !string.IsNullOrWhiteSpace(flag?.DisplayName) ? flag.DisplayName : char.ToUpperInvariant(key[0]) + key[1..];

    /// <summary>Canonical names are stored in lower case, so typed text is compared the same way.</summary>
#pragma warning disable CA1308 // Normalisation to lower case matches the stored canonical names
    private static string Key(string? name) => (name ?? "").Trim().ToLowerInvariant();
#pragma warning restore CA1308
}
