using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// One ingredient line as the ingest hands it over (amount and unit already parsed).
/// <paramref name="Raw"/> is the line as written: it tells a part of a food, another state of it and
/// a frying bath from an amount of the plain food that is eaten.
/// </summary>
public sealed record NutritionInputLine(string CanonicalName, decimal? Amount, string? Unit, string? Raw = null);

/// <summary>
/// A counted line: grams and values for the recipe's own servings. A flagged line also names
/// its flag and holds one value set per substitute candidate, in the flag's candidate order
/// (null = the substitute's food is not in the table, not counted for that candidate).
/// </summary>
public sealed record NutritionLine(int Index, decimal Grams, Nutrients Values, int? Flag, IReadOnlyList<Nutrients?>? Swaps);

/// <summary>Nutrition of one recipe as the ingest stores it (ADR 0031, <c>nutrition_json</c> v1).</summary>
public sealed record RecipeNutrition(
    decimal Coverage,
    IReadOnlyList<NutritionLine> Lines,
    IReadOnlyList<int> Skipped,
    IReadOnlyList<int> Negligible,
    NutritionScores? Scores = null)
{
    /// <summary>
    /// Version of the stored shape: 2 = a vector may carry calcium (mg) as its ninth value;
    /// version 1 vectors have only the eight declared values.
    /// </summary>
    public const int Version = 2;
}

/// <summary>
/// Turns the lines of a recipe into per-line nutrient values (ADR 0031). Ingest only, pure and
/// deterministic: same lines, same table, same result. Nothing is guessed: a line without a
/// food or without convertible grams is "not counted" (<see cref="RecipeNutrition.Skipped"/>).
/// </summary>
public sealed partial class NutritionCalculator(NutritionKnowledge knowledge)
{
    /// <summary>From this weight on, fat "for deep-frying" is a bath that mostly stays in the pot.</summary>
    private const decimal FryingBathGrams = 100m;

    /// <summary>Computes the values for <paramref name="lines"/> and the flags the scorer collected.</summary>
    /// <param name="lines">All ingredient lines, in recipe order.</param>
    /// <param name="flags">The flags of these lines (one per flagged line, in line order, as <see cref="RecipeScorer.CollectFlags"/> returns them).</param>
    public RecipeNutrition Calculate(IReadOnlyList<NutritionInputLine> lines, IReadOnlyList<FlaggedIngredient> flags)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(flags);
        var flagOfLine = FlagsByLine(lines, flags);
        var counted = new List<NutritionLine>();
        var groups = new List<LineWeight>();
        var skipped = new List<int>();
        var negligible = new List<int>();

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var entry = knowledge.Match(line);
            if (IsNegligible(line, entry))
            {
                negligible.Add(i);
                continue;
            }

            var food = entry is null ? null : knowledge.Food(entry.Food);
            var grams = entry is null ? null : EatenGrams(entry, line);
            if (food is null || grams is not { } g)
            {
                skipped.Add(i);
                continue;
            }

            var values = food.ForGrams(g);
            var flag = flagOfLine.TryGetValue(i, out var f) ? f : (int?)null;
            var group = knowledge.Group(entry!.Food);
            var swaps = flag is { } index ? Swaps(flags[index], line, g, values) : null;
            counted.Add(new NutritionLine(i, Math.Round(g, 1, MidpointRounding.AwayFromZero), values, flag, swaps));
            groups.Add(new LineWeight(group, flag is { } at ? SwapGroups(flags[at], line, g, group) : null));
        }

        var countable = lines.Count - negligible.Count;
        var coverage = countable == 0 ? 0m : Math.Round((decimal)counted.Count / countable, 2, MidpointRounding.AwayFromZero);
        // Scores only when every line that is not negligible was counted: a skipped line (often a
        // vegetable given in pieces) would silently drop out of the plate and the Nutri-Score.
        var scores = skipped.Count == 0 ? NutritionScoring.Score(counted, groups, flags) : null;
        return new RecipeNutrition(coverage, counted, skipped, negligible, scores);
    }

    /// <summary>
    /// Grams of the line, or null when they would be wrong rather than unknown: a litre of oil for
    /// deep-frying is not eaten. Potatoes for the fryer are.
    /// </summary>
    private decimal? EatenGrams(NutritionFoodEntry entry, NutritionInputLine line)
    {
        var grams = NutritionKnowledge.Grams(entry, line);
        return grams >= FryingBathGrams && knowledge.Group(entry.Food) == FoodGroup.Fat && DeepFrying().IsMatch(line.Raw ?? string.Empty) ? null : grams;
    }

    [GeneratedRegex(@"\b(?:zum|fürs?)\s+(?:\p{L}+\s+(?:und|oder)\s+)?(?:Frittieren|Fritieren|Ausbacken|Ausbraten)\b|\bFritt?ier(?:öl|fett)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DeepFrying();

    /// <summary>
    /// Pinches are negligible; so are entries marked "always" (pepper, water) and those marked
    /// "without amount" (salt) when the line has none. Negligible lines never lower the coverage.
    /// </summary>
    private static bool IsNegligible(NutritionInputLine line, NutritionFoodEntry? entry) =>
        NutritionKnowledge.IsPinch(line.Unit)
        || entry?.Negligible == NutritionNegligible.Always
        || (entry?.Negligible == NutritionNegligible.WithoutAmount && line.Amount is not > 0m);

    /// <summary>
    /// One value set per candidate: label check = same food; otherwise the substitute's food at
    /// the amount the adapted recipe names (<see cref="SubstituteWeight"/>).
    /// </summary>
    private List<Nutrients?> Swaps(FlaggedIngredient flag, NutritionInputLine line, decimal grams, Nutrients original) =>
        [.. flag.Candidates.Select(c => c.LabelCheck ? original : Substitute(c, line, grams))];

    private Nutrients? Substitute(Substitution candidate, NutritionInputLine line, decimal grams) =>
        SubstituteWeight(candidate, line, grams) is var (entry, weight) ? knowledge.Food(entry.Food)?.ForGrams(weight) : null;

    /// <summary>
    /// Food group and grams per candidate, for the scores: label check = the original's group and
    /// grams, otherwise the substitute's food at the grams <see cref="Substitute"/> used.
    /// </summary>
    private List<SwapWeight> SwapGroups(FlaggedIngredient flag, NutritionInputLine line, decimal grams, FoodGroup original) =>
        [.. flag.Candidates.Select(c => !c.LabelCheck && SubstituteWeight(c, line, grams) is var (entry, weight)
            ? new SwapWeight(knowledge.Group(entry.Food), weight)
            : new SwapWeight(original, grams))];

    /// <summary>
    /// Food and grams of a substitute, or null when it is not counted. The amount is the one of the
    /// adapted recipe and the shopping list: the substitute's own unit where the knowledge base names
    /// one ("1 EL" of linseed per egg), else the line's amount times its ratio. It is converted by the
    /// substitute's own density or piece weight (oat drink for cream), else from the original's grams.
    /// </summary>
    private (NutritionFoodEntry Entry, decimal Grams)? SubstituteWeight(Substitution candidate, NutritionInputLine line, decimal grams)
    {
        if (knowledge.Match(candidate.Fixes?.SubstituteKey ?? WithoutParentheses(candidate.ToDisplay)) is not { } match)
        {
            return null;
        }

        if (line.Amount is > 0m && candidate.Units.FirstOrDefault(u => UnitSwap.Matches(u.From, line.Unit)) is { } swap)
        {
            var own = NutritionKnowledge.Grams(match, line.Amount * Exact(swap.Ratio), swap.Unit);
            return own is { } weight ? (match, weight) : null;
        }

        var ratio = candidate.Ratio is > 0 and var r ? Exact(r) : 1m;
        var scaled = line with { Amount = line.Amount * ratio };
        // A spoon of wine becomes a spoon of ready broth; only broth powder is replaced by powder.
        var entry = knowledge.IsUnitFood(knowledge.Match(line)) ? knowledge.ForUnit(match, line) : match;
        return entry is null ? null : (entry, NutritionKnowledge.Grams(entry, scaled) ?? (grams * ratio));
    }

    /// <summary>The ratio as the knowledge base writes it, without the noise of its binary form.</summary>
    private static decimal Exact(double ratio) => Math.Round((decimal)ratio, 6, MidpointRounding.AwayFromZero);

    private static string WithoutParentheses(string display)
    {
        var paren = display.IndexOf('(', StringComparison.Ordinal);
        return (paren >= 0 ? display[..paren] : display).Trim();
    }

    /// <summary>
    /// The flag of each line: flags come one per flagged line in line order, so each flag
    /// belongs to the next line with its canonical name.
    /// </summary>
    private static Dictionary<int, int> FlagsByLine(IReadOnlyList<NutritionInputLine> lines, IReadOnlyList<FlaggedIngredient> flags)
    {
        var result = new Dictionary<int, int>();
        var line = 0;
        for (var f = 0; f < flags.Count; f++)
        {
            while (line < lines.Count && !string.Equals(lines[line].CanonicalName, flags[f].CanonicalName, StringComparison.Ordinal))
            {
                line++;
            }

            if (line == lines.Count)
            {
                break;
            }

            result[line] = f;
            line++;
        }

        return result;
    }
}
