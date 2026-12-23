using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Nutrition in the food diary: snapshot of a meal and the sums per day, week and period.</summary>
public sealed class DiaryNutritionTests
{
    private static readonly TimeSpan Zone = TimeSpan.FromHours(1);

    private static DateOnly Local(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(Zone).DateTime);

    private static DiaryEntry Meal(DateTimeOffset at, decimal? kcal) =>
        new("", "kim", at, DiaryKind.Meal, Title: "Essen", Nutrition: kcal is { } k ? new MealNutrition(new Nutrients(k, 10, 2, 50, 5, 3, 20, 1)) : null);

    private static DateTimeOffset On(int day, int hour = 12) => new(2026, 12, day, hour, 0, 0, Zone);

    [Fact]
    public void Snapshot_KeepsCertainValues_RoundedToOneDecimal_AndMarksRoughOnes()
    {
        var values = new Nutrients(612.345m, 20.06m, 0, 0, 0, 0, 0, 0.349m);

        var estimate = DiaryNutrition.Snapshot(new NutritionPerServing(values, NutritionCertainty.Estimate, [], []));
        var rough = DiaryNutrition.Snapshot(new NutritionPerServing(values, NutritionCertainty.Rough, [3], []));

        Assert.Equal(new MealNutrition(new Nutrients(612.3m, 20.1m, 0, 0, 0, 0, 0, 0.3m)), estimate);
        Assert.True(rough!.Rough);
    }

    [Fact]
    public void Snapshot_IsNull_WhenTooUncertainOrUnknown()
    {
        Assert.Null(DiaryNutrition.Snapshot(new NutritionPerServing(Nutrients.Zero, NutritionCertainty.None, [0, 1], [])));
        Assert.Null(DiaryNutrition.Snapshot(null));
    }

    [Fact]
    public void Total_SumsMealsWithValues_CountsTheOthers_AndIgnoresComplaints()
    {
        var complaint = new DiaryEntry("", "kim", On(7), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2);

        var total = DiaryNutrition.Total([Meal(On(7, 8), 400), Meal(On(7, 12), 600), Meal(On(7, 19), null), complaint]);

        Assert.Equal((1000m, 2, 3, false), (total!.Values.EnergyKcal, total.Counted, total.Meals, total.Complete));
        Assert.Null(DiaryNutrition.Total([Meal(On(7), null), complaint]));
    }

    [Fact]
    public void DailyAverage_DividesByDaysWithValues_Only()
    {
        // Day 7 has 1800 kcal, day 8 only free text, day 9 has 1200 kcal: average over two days.
        var average = DiaryNutrition.DailyAverage([Meal(On(7, 8), 800), Meal(On(7, 19), 1000), Meal(On(8), null), Meal(On(9), 1200)], Local);

        Assert.Equal((1500m, 2, 1), (average!.Value.PerDay.EnergyKcal, average.Value.Days, average.Value.Uncounted));
        Assert.Null(DiaryNutrition.DailyAverage([Meal(On(8), null)], Local));
    }

    [Fact]
    public void DailyAverage_UsesTheLocalDay()
    {
        // 23:30 UTC on the 7th is already the 8th in the household's zone.
        var late = new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.Zero);

        var average = DiaryNutrition.DailyAverage([Meal(late, 500), Meal(On(8, 12), 500)], Local);

        Assert.Equal((1000m, 1), (average!.Value.PerDay.EnergyKcal, average.Value.Days));
    }

    [Fact]
    public void Weeks_StartOnMonday_NewestFirst_WithoutEmptyWeeks()
    {
        // 2026-12-06 is a Sunday, 2026-12-07 a Monday.
        var weeks = DiaryNutrition.Weeks([Meal(On(6), 700), Meal(On(7), 500), Meal(On(8), 600), Meal(On(15), null)], Local);

        Assert.Equal(
            [(new DateOnly(2026, 12, 7), 1100m, 2), (new DateOnly(2026, 11, 30), 700m, 1)],
            weeks.Select(w => (w.Monday, w.Total.Values.EnergyKcal, w.Days)));
    }

    [Theory]
    [InlineData(2026, 12, 7, 7)]
    [InlineData(2026, 12, 13, 7)]
    [InlineData(2026, 12, 14, 14)]
    public void MondayOf_IsTheWeeksFirstDay(int year, int month, int day, int monday) =>
        Assert.Equal(new DateOnly(year, month, monday), DiaryNutrition.MondayOf(new DateOnly(year, month, day)));

    /// <summary>A meal with values estimated from a photo.</summary>
    private static DiaryEntry Guessed(DateTimeOffset at, decimal kcal)
    {
        var values = Nutrients.Zero with { EnergyKcal = kcal };
        return Meal(at, null) with { Nutrition = new MealNutrition(values, Rough: true, new NutrientSpan(values, values)) };
    }

    [Fact]
    public void PhotoEstimate_CountsForTheDayLineOnly()
    {
        List<DiaryEntry> entries = [Meal(On(7, 8), 400), Guessed(On(7, 12), 700), Guessed(On(8), 900)];

        var day = DiaryNutrition.TotalWithEstimates(entries)!;
        Assert.Equal((2000m, 3, true), (day.Values.EnergyKcal, day.Counted, day.Estimated));

        var calculated = DiaryNutrition.Total(entries)!;
        Assert.Equal((400m, 1, 3, false), (calculated.Values.EnergyKcal, calculated.Counted, calculated.Meals, calculated.Estimated));

        var (perDay, days, uncounted) = DiaryNutrition.DailyAverage(entries, Local)!.Value;
        Assert.Equal((400m, 1, 2), (perDay.EnergyKcal, days, uncounted));

        Assert.Equal(1, Assert.Single(DiaryNutrition.Weeks(entries, Local)).Days);
    }

    [Fact]
    public void DayLine_WithoutPhotoEstimates_IsTheSameAsTheCalculatedOne()
    {
        List<DiaryEntry> entries = [Meal(On(7, 8), 400), Meal(On(7, 12), null)];

        Assert.Equal(DiaryNutrition.Total(entries), DiaryNutrition.TotalWithEstimates(entries));
        Assert.Null(DiaryNutrition.TotalWithEstimates([Meal(On(7), null)]));
    }

    [Fact]
    public void Calculated_LeavesOutPhotoEstimates()
    {
        Assert.NotNull(DiaryNutrition.Calculated(Meal(On(7), 400)));
        Assert.Null(DiaryNutrition.Calculated(Meal(On(7), null)));
        Assert.Null(DiaryNutrition.Calculated(Guessed(On(7), 700)));
    }
}
