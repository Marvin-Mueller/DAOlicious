using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// One flag for a food from the flags of all its recipe lines. Recipes can disagree ("Käse" once
/// matured, once fresh), so every load, trait and gap counts on its own: no line hides what
/// another one says, whatever order the recipes come in.
/// </summary>
internal static class StrictestFlag
{
    /// <summary>
    /// The strictest reading of the flags. The names come from the first one; amount and
    /// cooking of a single recipe line are dropped, because they say nothing about the food.
    /// </summary>
    /// <param name="flags">Flags of the same food, the richest first; not empty.</param>
    public static FlaggedIngredientDto Of(IReadOnlyList<FlaggedIngredientDto> flags)
    {
        var lines = flags.Select(f => (Flag: f, Food: RecipeEvaluation.ToDomain(f))).ToList();
        // Lower is worse.
        var histamine = lines.Min(l => l.Food.HistamineClass);
        var worst = lines.Where(l => l.Food.HistamineClass == histamine).ToList();
        var lactose = lines.Max(l => l.Food.Lactose);
        List<string> contains = [.. flags.SelectMany(f => f.Contains ?? []).Distinct(StringComparer.OrdinalIgnoreCase)];
        List<string> may = [.. flags.SelectMany(f => f.MayContain ?? []).Distinct(StringComparer.OrdinalIgnoreCase).Except(contains, StringComparer.OrdinalIgnoreCase)];
        var gap = KnowledgeGapRule.Combine(lines.Select(l => l.Food.Gap));
        // "Check the label" keeps the food itself, so it only helps where that line is as strict as the result.
        List<SubstitutionDto> swaps = [.. lines
            .SelectMany(l => Candidates(l.Flag).Where(s => !s.LabelCheck || IsAsStrict(l.Food)))
            .DistinctBy(s => s.ToDisplay, StringComparer.OrdinalIgnoreCase)];
        return flags[0] with
        {
            HistamineClass = histamine.ToString(),
            FreshnessDependent = worst.TrueForAll(l => l.Food.FreshnessDependent),
            Mechanisms = [.. worst.SelectMany(l => l.Flag.Mechanisms).Distinct(StringComparer.OrdinalIgnoreCase)],
            Lactose = lactose.ToString(),
            Contains = contains,
            MayContain = may,
            SuggestedSubstitution = swaps.FirstOrDefault(),
            Alternatives = swaps,
            Gap = gap == KnowledgeGap.None ? null : gap.ToString(),
            HeatLabile = [.. flags.SelectMany(f => f.HeatLabile ?? []).Distinct(StringComparer.OrdinalIgnoreCase).Where(t => flags.All(f => IsLabileIn(f, t)))],
            Doses = null,
            Grams = null,
            Heat = null,
        };

        bool IsAsStrict(FlaggedIngredient food)
        {
            return food.HistamineClass == histamine && food.Lactose == lactose
                && contains.TrueForAll(t => food.Contains.HasFlag(RecipeEvaluation.ParseTraits([t])));
        }
    }

    private static IReadOnlyList<SubstitutionDto> Candidates(FlaggedIngredientDto flag) => flag switch
    {
        { Alternatives: { Count: > 0 } all } => all,
        { SuggestedSubstitution: { } only } => [only],
        _ => [],
    };

    /// <summary>Cooking removes the trait from this line, or the line does not carry it.</summary>
    private static bool IsLabileIn(FlaggedIngredientDto flag, string trait) =>
        flag.HeatLabile?.Contains(trait, StringComparer.OrdinalIgnoreCase) == true
        || !(flag.Contains ?? []).Concat(flag.MayContain ?? []).Contains(trait, StringComparer.OrdinalIgnoreCase);
}
