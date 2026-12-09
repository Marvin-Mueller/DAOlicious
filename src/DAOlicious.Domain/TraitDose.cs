namespace DAOlicious.Domain;

/// <summary>
/// Content of dose-sensitive traits in one food (knowledge base, ingest only, ADR 0028).
/// </summary>
/// <param name="GramsPer100G">Grams of the trait's substance per 100 g of the food, per trait.</param>
/// <param name="GramsPerUnit">Grams of the food per recipe unit ("el", "stück", "ml"; "" = a bare count).</param>
public sealed record DoseContent(
    IReadOnlyDictionary<FoodTraits, decimal> GramsPer100G,
    IReadOnlyDictionary<string, decimal> GramsPerUnit);

/// <summary>What the dose rule needs from one recipe line: its traits, amount and content data.</summary>
public sealed record DoseLine(FoodTraits Traits, Quantity? Amount, DoseContent? Content);

/// <summary>Dose data from the knowledge base (implemented in DAOlicious.Knowledge).</summary>
public interface ITraitDoseLookup
{
    /// <summary>Published threshold per serving, in grams of the substance, per trait.</summary>
    IReadOnlyDictionary<FoodTraits, decimal> Thresholds { get; }

    /// <summary>Content data of the food behind a canonical name, or null when none is known.</summary>
    DoseContent? Lookup(string canonicalName);

    /// <summary>
    /// Content data for one recipe line: like <see cref="Lookup(string)"/>, but the raw line may
    /// mark a form (dried, candied) whose content differs from the canonical name's.
    /// </summary>
    DoseContent? Lookup(string canonicalName, string rawText) => Lookup(canonicalName);
}

/// <summary>
/// Amount class per dose-sensitive trait of a recipe line (ADR 0028). Pure; runs at ingest.
/// Nothing turns small by guessing: a missing amount, servings, unit or content is
/// <see cref="DoseClass.Unknown"/>, which always counts at runtime.
/// </summary>
public static class TraitDoseRule
{
    /// <summary>Traits a person can mark as "small amounts are fine".</summary>
    public const FoodTraits Dosable = FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.Fructans;

    /// <summary>Units that are grams of the food for every ingredient.</summary>
    private static readonly Dictionary<string, decimal> MassUnits = new(StringComparer.OrdinalIgnoreCase)
    {
        ["g"] = 1m,
        ["kg"] = 1000m,
    };

    /// <summary>
    /// The class per dose-sensitive trait the line has, or null when it has none with a
    /// threshold (no entry is stored then).
    /// </summary>
    public static IReadOnlyDictionary<FoodTraits, DoseClass>? Classify(
        FoodTraits traits,
        Quantity? amount,
        int? servings,
        DoseContent? content,
        IReadOnlyDictionary<FoodTraits, decimal> thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        var dosed = thresholds.Keys.Where(t => (traits & t) == t && (t & Dosable) == t).Order().ToList();
        if (dosed.Count == 0)
        {
            return null;
        }

        var grams = GramsPerServing(amount, servings, content);
        return dosed.ToDictionary(t => t, t => ClassOf(grams, content, t, thresholds[t]));
    }

    /// <summary>
    /// Classes every line of one recipe. The cut-off is per serving of the dish, so the lines
    /// classed small are summed per trait: when together they reach the threshold (two "1 TL
    /// Honig" for glaze and dressing), each of them is large. Unknown lines stay unknown.
    /// </summary>
    /// <returns>One entry per line, in order; null for a line without a dose-sensitive trait.</returns>
    public static IReadOnlyList<IReadOnlyDictionary<FoodTraits, DoseClass>?> ClassifyRecipe(
        IReadOnlyList<DoseLine> lines,
        int? servings,
        IReadOnlyDictionary<FoodTraits, decimal> thresholds)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(thresholds);
        var classes = lines.Select(l => Classify(l.Traits, l.Amount, servings, l.Content, thresholds)).ToList();
        foreach (var (trait, threshold) in thresholds)
        {
            var small = Enumerable.Range(0, lines.Count)
                .Where(i => classes[i] is { } c && c.TryGetValue(trait, out var dose) && dose == DoseClass.Small)
                .ToList();
            var sum = small.Sum(i => SubstancePerServing(lines[i], servings, trait) ?? 0m);
            if (sum < threshold)
            {
                continue;
            }

            foreach (var i in small)
            {
                classes[i] = new Dictionary<FoodTraits, DoseClass>(classes[i]!) { [trait] = DoseClass.Large };
            }
        }

        return classes;
    }

    /// <summary>Grams of the trait's substance per serving of one line, or null when unknown.</summary>
    private static decimal? SubstancePerServing(DoseLine line, int? servings, FoodTraits trait) =>
        GramsPerServing(line.Amount, servings, line.Content) is { } food
        && line.Content is not null
        && line.Content.GramsPer100G.TryGetValue(trait, out var per100)
            ? food * per100 / 100m
            : null;

    /// <summary>Grams of the food per serving, or null when it cannot be known.</summary>
    public static decimal? GramsPerServing(Quantity? amount, int? servings, DoseContent? content)
    {
        if (amount is not { Amount: > 0 } quantity || servings is not > 0)
        {
            return null;
        }

        var factor = GramsPerUnit(quantity.Unit.Trim(), content);
        return factor is { } grams ? quantity.Amount * grams / servings.Value : null;
    }

    private static decimal? GramsPerUnit(string unit, DoseContent? content) =>
        MassUnits.TryGetValue(unit, out var mass) ? mass : OwnGrams(unit, content);

    private static decimal? OwnGrams(string unit, DoseContent? content) =>
        content is not null && content.GramsPerUnit.TryGetValue(unit, out var own) ? own : null;

    private static DoseClass ClassOf(decimal? grams, DoseContent? content, FoodTraits trait, decimal threshold)
    {
        if (grams is not { } food || content is null || !content.GramsPer100G.TryGetValue(trait, out var per100))
        {
            return DoseClass.Unknown;
        }

        // The published cut-offs are "low" below the value, so equal counts as large.
        return food * per100 / 100m < threshold ? DoseClass.Small : DoseClass.Large;
    }
}
