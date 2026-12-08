using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Nutri-Score letter (2023 method) and balanced-plate parts of one variant of a dish.</summary>
public sealed record DishScore(char NutriScore, PlateParts Plate);

/// <summary>
/// Scores of a recipe as the ingest stores them (ADR 0031, point 6): for the original and for
/// the default substitution, the candidate <see cref="VerdictRule.ChooseSubstitution"/> picks
/// for <see cref="IntoleranceSettings.Default"/> per flag (null = the flag keeps its original).
/// The runtime shows <see cref="Default"/> when the party picks the same candidates, otherwise
/// <see cref="Original"/>; it never computes a score.
/// </summary>
public sealed record NutritionScores(DishScore Original, DishScore Default, IReadOnlyList<int?> DefaultPicks);

/// <summary>Food group and grams a substitute candidate brings into a line (for the scores).</summary>
public sealed record SwapWeight(FoodGroup Group, decimal Grams);

/// <summary>Food group of a counted line and, for a flagged line, of each candidate.</summary>
public sealed record LineWeight(FoodGroup Group, IReadOnlyList<SwapWeight>? Swaps);

/// <summary>Computes <see cref="NutritionScores"/> from the counted lines. Ingest only, pure.</summary>
public static class NutritionScoring
{
    /// <summary>Share of the weight from which a dish counts as a red meat or a cheese dish for the Nutri-Score.</summary>
    public const decimal DominantShare = 0.5m;

    /// <summary>Scores for the original and the default substitution; null when nothing was counted.</summary>
    /// <param name="lines">Counted lines.</param>
    /// <param name="groups">Food group per counted line and group and grams per substitute candidate (same order as <paramref name="lines"/>).</param>
    /// <param name="flags">The recipe's flags.</param>
    public static NutritionScores? Score(
        IReadOnlyList<NutritionLine> lines,
        IReadOnlyList<LineWeight> groups,
        IReadOnlyList<FlaggedIngredient> flags)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(flags);
        var picks = DefaultPicks(flags);
        var original = Variant(lines.Select((l, i) => (l.Grams, (Nutrients?)l.Values, groups[i].Group)));
        var substituted = Variant(lines.Select((l, i) =>
            l.Flag is { } f && picks[f] is { } p && l.Swaps is { } swaps && groups[i].Swaps is { } swapWeights
                ? (swapWeights[p].Grams, swaps[p], swapWeights[p].Group)
                : (l.Grams, (Nutrients?)l.Values, groups[i].Group)));
        return original is null || substituted is null ? null : new NutritionScores(original, substituted, picks);
    }

    /// <summary>
    /// Per flag the candidate index the runtime picks for the default settings, or null when the
    /// flag is no problem for them or no candidate solves it (the original stays).
    /// </summary>
    public static IReadOnlyList<int?> DefaultPicks(IReadOnlyList<FlaggedIngredient> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        IReadOnlyList<IntoleranceSettings> audience = [IntoleranceSettings.Default];
        return [.. flags.Select(flag =>
        {
            if (!VerdictRule.IsProblematicForAny(flag, audience) || VerdictRule.ChooseSubstitution(flag, audience) is not { } chosen)
            {
                return (int?)null;
            }

            var index = flag.Candidates.ToList().IndexOf(chosen);
            return index < 0 ? null : index;
        })];
    }

    /// <summary>
    /// Score of one variant: per 100 g of the summed raw weight. A line whose substitute is not
    /// in the table (null values) is left out of this variant. Null when no weight is left.
    /// </summary>
    private static DishScore? Variant(IEnumerable<(decimal Grams, Nutrients? Values, FoodGroup Group)> lines)
    {
        var counted = lines.Where(l => l.Values is not null && l.Grams > 0).ToList();
        var grams = counted.Sum(l => l.Grams);
        if (grams <= 0)
        {
            return null;
        }

        var per100g = counted.Aggregate(Nutrients.Zero, (sum, l) => sum + l.Values!).Scale(100m / grams);
        var byGroup = counted.GroupBy(l => l.Group).Select(g => new GroupGrams(g.Key, g.Sum(l => l.Grams))).ToList();
        decimal Share(params FoodGroup[] members)
        {
            return byGroup.Where(g => members.Contains(g.Group)).Sum(g => g.Grams) / grams;
        }

        var nutri = NutriScore2023.Grade(
            per100g,
            Share(FoodGroup.Vegetable, FoodGroup.Fruit, FoodGroup.Legume) * 100m,
            redMeat: Share(FoodGroup.RedMeat) >= DominantShare,
            cheese: Share(FoodGroup.Cheese) >= DominantShare);
        return new DishScore(nutri, PlateCheck.Parts(byGroup));
    }
}
