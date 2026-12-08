namespace DAOlicious.Domain;

/// <summary>
/// A counted recipe line as the ingest stored it in <c>nutrition_json</c> (ADR 0031): line index,
/// grams, values for the recipe's own servings and, on a flagged line, the stored flag's index and
/// one value set per substitute candidate (null = that substitute is not counted).
/// </summary>
public sealed record StoredNutritionLine(int Index, decimal Grams, Nutrients Values, int? Flag = null, IReadOnlyList<Nutrients?>? Swaps = null);

/// <summary>The stored nutrition of one recipe (<c>nutrition_json</c> v1, ADR 0031).</summary>
public sealed record StoredNutrition(
    decimal Coverage,
    IReadOnlyList<StoredNutritionLine> Lines,
    IReadOnlyList<int> Skipped,
    IReadOnlyList<int> Negligible);

/// <summary>How far the shown values can be trusted (ADR 0031, point 4).</summary>
public enum NutritionCertainty
{
    /// <summary>Too few lines counted: show nothing.</summary>
    None = 0,

    /// <summary>At least 80 % of the lines counted: "rough estimate", naming what was not counted.</summary>
    Rough = 1,

    /// <summary>Every line that matters counted: values with "≈".</summary>
    Estimate = 2,
}

/// <summary>
/// Nutrition of one serving for a party: the summed values, how certain they are, the recipe lines
/// that were not counted and the lines counted with a substitute instead of the original.
/// </summary>
public sealed record NutritionPerServing(
    Nutrients Values,
    NutritionCertainty Certainty,
    IReadOnlyList<int> NotCounted,
    IReadOnlyList<int> Swapped);

/// <summary>
/// Runtime half of ADR 0031, point 5: sums the stored per-line values with the substitute the
/// evaluation chose for the party and divides by the servings. Pure, no knowledge base, no
/// scoring; values are per person and never scaled by the number of people.
/// </summary>
public static class NutritionSummary
{
    /// <summary>Share of counted lines from which a "rough estimate" is still shown.</summary>
    public const decimal RoughFrom = 0.8m;

    /// <summary>
    /// One serving of <paramref name="stored"/>. <paramref name="chosenCandidate"/> gives, per
    /// stored flag index, the position of the candidate the party uses (null = the original stays).
    /// Returns null when the servings are unknown, so a per-person value cannot exist.
    /// </summary>
    public static NutritionPerServing? For(StoredNutrition stored, Func<int, int?> chosenCandidate, int? servings)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(chosenCandidate);
        if (servings is not > 0)
        {
            return null;
        }

        var total = Nutrients.Zero;
        List<int> notCounted = [.. stored.Skipped];
        List<int> swapped = [];
        foreach (var line in stored.Lines)
        {
            var candidate = line.Flag is { } flag ? chosenCandidate(flag) : null;
            if (candidate is not { } c)
            {
                total += line.Values;
                continue;
            }

            // A substitute whose food is not in the table is not counted, never the original's values.
            if (line.Swaps is { } swaps && c >= 0 && c < swaps.Count && swaps[c] is { } values)
            {
                total += values;
                swapped.Add(line.Index);
            }
            else
            {
                notCounted.Add(line.Index);
            }
        }

        notCounted.Sort();
        var relevant = stored.Lines.Count + stored.Skipped.Count;
        var coverage = relevant == 0 ? 0m : (decimal)(relevant - notCounted.Count) / relevant;
        var certainty = NutritionCertainty.None;
        if (relevant > 0 && coverage >= RoughFrom)
        {
            certainty = notCounted.Count == 0 ? NutritionCertainty.Estimate : NutritionCertainty.Rough;
        }

        return new NutritionPerServing(total.Scale(1m / servings.Value), certainty, notCounted, swapped);
    }
}

/// <summary>
/// Reference intakes for an average adult (8400 kJ / 2000 kcal), EU regulation 1169/2011,
/// annex XIII part B. Fibre has none.
/// </summary>
public static class ReferenceIntake
{
    /// <summary>The reference values in <see cref="Nutrients"/> order; fibre is 0 (no reference).</summary>
    public static readonly Nutrients Adult = new(
        EnergyKcal: 2000m, Fat: 70m, Saturates: 20m, Carbohydrate: 260m, Sugars: 90m, Fibre: 0m, Protein: 50m, Salt: 6m);

    /// <summary>Whole percent of the reference intake; null where there is no reference (fibre).</summary>
    public static int? Percent(decimal amount, decimal reference) =>
        reference <= 0m ? null : (int)Math.Round(amount / reference * 100m, MidpointRounding.AwayFromZero);
}
