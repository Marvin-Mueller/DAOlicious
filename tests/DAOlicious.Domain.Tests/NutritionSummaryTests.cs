namespace DAOlicious.Domain.Tests;

/// <summary>Runtime sums of stored nutrition (ADR 0031, point 5): swaps, servings, certainty.</summary>
public sealed class NutritionSummaryTests
{
    private static readonly Nutrients Potatoes = new(616, 0.8m, 0.2m, 132, 6.4m, 16, 16, 0);
    private static readonly Nutrients Cream = new(584, 60, 38, 6.4m, 6.4m, 0, 4.8m, 0.2m);
    private static readonly Nutrients LactoseFreeCream = new(560, 58, 36, 6, 6, 0, 5, 0.2m);

    private static StoredNutrition Gratin(IReadOnlyList<int>? skipped = null, Nutrients?[]? swaps = null) => new(
        1m,
        [
            new StoredNutritionLine(0, 800, Potatoes),
            new StoredNutritionLine(1, 200, Cream, Flag: 0, Swaps: swaps ?? [LactoseFreeCream, null]),
        ],
        skipped ?? [],
        [3]);

    private static int? Original(int flag) => null;

    [Fact]
    public void WithoutSwaps_SumsAllLinesAndDividesByServings()
    {
        var result = NutritionSummary.For(Gratin(), Original, servings: 4)!;

        Assert.Equal((616m + 584m) / 4, result.Values.EnergyKcal);
        Assert.Equal((16m + 4.8m) / 4, result.Values.Protein);
        Assert.Equal(NutritionCertainty.Estimate, result.Certainty);
        Assert.Empty(result.NotCounted);
        Assert.Empty(result.Swapped);
    }

    [Fact]
    public void ChosenCandidate_ReplacesTheFlaggedLine()
    {
        var result = NutritionSummary.For(Gratin(), flag => flag == 0 ? 0 : null, servings: 4)!;

        Assert.Equal((616m + 560m) / 4, result.Values.EnergyKcal);
        Assert.Equal([1], result.Swapped);
    }

    [Fact]
    public void CandidateNotInTheTable_IsNotCounted_NeverTheOriginal()
    {
        var result = NutritionSummary.For(Gratin(), _ => 1, servings: 4)!;

        Assert.Equal(616m / 4, result.Values.EnergyKcal);
        Assert.Equal([1], result.NotCounted);
        // One of two lines left: below the 80 % needed for a rough estimate.
        Assert.Equal(NutritionCertainty.None, result.Certainty);
    }

    [Fact]
    public void SwapOfAnIdenticalVector_ChangesNothing()
    {
        var same = NutritionSummary.For(Gratin(swaps: [Cream]), _ => 0, servings: 2)!;
        var original = NutritionSummary.For(Gratin(), Original, servings: 2)!;

        Assert.Equal(original.Values, same.Values);
    }

    [Fact]
    public void DoublingServings_HalvesTheValues()
    {
        var four = NutritionSummary.For(Gratin(), Original, servings: 4)!;
        var eight = NutritionSummary.For(Gratin(), Original, servings: 8)!;

        Assert.Equal(four.Values.Scale(0.5m), eight.Values);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void UnknownServings_GiveNoValues(int? servings) =>
        Assert.Null(NutritionSummary.For(Gratin(), Original, servings));

    [Fact]
    public void FromEightyPercent_IsARoughEstimate_NamingTheMissingLine()
    {
        StoredNutrition stored = new(
            0.8m,
            [.. Enumerable.Range(0, 4).Select(i => new StoredNutritionLine(i, 100, Potatoes))],
            [5],
            []);

        var result = NutritionSummary.For(stored, Original, servings: 1)!;

        Assert.Equal(NutritionCertainty.Rough, result.Certainty);
        Assert.Equal([5], result.NotCounted);
    }

    [Fact]
    public void BelowEightyPercent_ShowsNothing()
    {
        StoredNutrition stored = new(0.75m, [.. Enumerable.Range(0, 3).Select(i => new StoredNutritionLine(i, 100, Potatoes))], [4], []);

        Assert.Equal(NutritionCertainty.None, NutritionSummary.For(stored, Original, servings: 1)!.Certainty);
    }

    [Fact]
    public void NoLinesAtAll_ShowsNothing() =>
        Assert.Equal(NutritionCertainty.None, NutritionSummary.For(new StoredNutrition(0, [], [], [2]), Original, 2)!.Certainty);

    [Theory]
    [InlineData(610, 2000, 31)]
    [InlineData(21, 20, 105)]
    [InlineData(5, 0, null)]
    public void ReferenceIntake_IsAWholePercent(int amount, int reference, int? expected) =>
        Assert.Equal(expected, ReferenceIntake.Percent(amount, reference));
}
