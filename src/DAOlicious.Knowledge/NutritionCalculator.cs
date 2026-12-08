using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>One ingredient line as the ingest hands it over (amount and unit already parsed).</summary>
public sealed record NutritionInputLine(string CanonicalName, decimal? Amount, string? Unit);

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
    IReadOnlyList<int> Negligible)
{
    /// <summary>Version of the stored shape.</summary>
    public const int Version = 1;
}

/// <summary>
/// Turns the lines of a recipe into per-line nutrient values (ADR 0031). Ingest only, pure and
/// deterministic: same lines, same table, same result. Nothing is guessed: a line without a
/// food or without convertible grams is "not counted" (<see cref="RecipeNutrition.Skipped"/>).
/// </summary>
public sealed class NutritionCalculator(NutritionKnowledge knowledge)
{
    /// <summary>Computes the values for <paramref name="lines"/> and the flags the scorer collected.</summary>
    /// <param name="lines">All ingredient lines, in recipe order.</param>
    /// <param name="flags">The flags of these lines (one per flagged line, in line order, as <see cref="RecipeScorer.CollectFlags"/> returns them).</param>
    public RecipeNutrition Calculate(IReadOnlyList<NutritionInputLine> lines, IReadOnlyList<FlaggedIngredient> flags)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(flags);
        var flagOfLine = FlagsByLine(lines, flags);
        var counted = new List<NutritionLine>();
        var skipped = new List<int>();
        var negligible = new List<int>();

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var entry = knowledge.Match(line.CanonicalName);
            if (IsNegligible(line, entry))
            {
                negligible.Add(i);
                continue;
            }

            var food = entry is null ? null : knowledge.Food(entry.Food);
            var grams = entry is null ? null : NutritionKnowledge.Grams(entry, line.Amount, line.Unit);
            if (food is null || grams is not { } g)
            {
                skipped.Add(i);
                continue;
            }

            var values = food.ForGrams(g);
            var flag = flagOfLine.TryGetValue(i, out var f) ? f : (int?)null;
            var swaps = flag is { } index ? Swaps(flags[index], line, g, values) : null;
            counted.Add(new NutritionLine(i, Math.Round(g, 1, MidpointRounding.AwayFromZero), values, flag, swaps));
        }

        var countable = lines.Count - negligible.Count;
        var coverage = countable == 0 ? 0m : Math.Round((decimal)counted.Count / countable, 2, MidpointRounding.AwayFromZero);
        return new RecipeNutrition(coverage, counted, skipped, negligible);
    }

    /// <summary>
    /// Pinches are negligible; so are entries marked "always" (pepper, water) and those marked
    /// "without amount" (salt) when the line has none. Negligible lines never lower the coverage.
    /// </summary>
    private static bool IsNegligible(NutritionInputLine line, NutritionFoodEntry? entry) =>
        NutritionKnowledge.IsPinch(line.Unit)
        || entry?.Negligible == NutritionNegligible.Always
        || (entry?.Negligible == NutritionNegligible.WithoutAmount && line.Amount is not > 0m);

    /// <summary>
    /// One value set per candidate: label check = same food; otherwise the substitute's food,
    /// with the line's amount converted by the substitute's own density or piece weight
    /// (oat drink for cream), else at the original's grams.
    /// </summary>
    private List<Nutrients?> Swaps(FlaggedIngredient flag, NutritionInputLine line, decimal grams, Nutrients original) =>
        [.. flag.Candidates.Select(c => c.LabelCheck ? original : Substitute(c, line, grams))];

    private Nutrients? Substitute(Substitution candidate, NutritionInputLine line, decimal grams)
    {
        var key = candidate.Fixes?.SubstituteKey ?? WithoutParentheses(candidate.ToDisplay);
        return knowledge.Match(key) is { } entry && knowledge.Food(entry.Food) is { } food
            ? food.ForGrams(NutritionKnowledge.Grams(entry, line.Amount, line.Unit) ?? grams)
            : null;
    }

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
