using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Nutrient gaps during an elimination phase: the person against their own weeks before.</summary>
public sealed class NutrientGapsTests
{
    private static readonly TimeSpan Zone = TimeSpan.FromHours(1);

    /// <summary>A Tuesday; the last completed week is Monday 30 November to Sunday 6 December.</summary>
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static DateOnly Local(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(Zone).DateTime);

    private static DateTimeOffset On(int month, int day, int hour = 12) => new(2026, month, day, hour, 0, 0, Zone);

    private static DiaryEntry Meal(DateTimeOffset at, decimal? fibre, decimal? calcium = null) =>
        new("", "kim", at, DiaryKind.Meal, Title: "Essen", Nutrition: fibre is { } f ? new MealNutrition(new Nutrients(500, 10, 2, 50, 5, f, 20, 1, calcium)) : null);

    private static DiaryEntry Phase(DateTimeOffset at, DietPhase phase, EliminationDiet diet = EliminationDiet.LowFodmap) =>
        new("", "kim", at, DiaryKind.Phase, Phase: phase, Diet: diet);

    /// <summary>Meals before a phase that starts on 30 November, then meals in the week after.</summary>
    private static List<DiaryEntry> Diary(decimal before, decimal lastWeek, int mealsBefore = 6, int mealsLastWeek = 4)
    {
        List<DiaryEntry> entries = [Phase(On(11, 30, 8), DietPhase.Avoidance)];
        entries.AddRange(Enumerable.Range(0, mealsBefore).Select(i => Meal(On(11, 10 + i), before)));
        entries.AddRange(Enumerable.Range(0, mealsLastWeek).Select(i => Meal(On(11, 30).AddDays(i), lastWeek)));
        return entries;
    }

    [Fact]
    public void NoPhase_NoGap()
    {
        var entries = Diary(8m, 2m).Where(e => e.Kind != DiaryKind.Phase);

        Assert.Empty(NutrientGaps.For(entries, Today, Local));
    }

    [Fact]
    public void ClearDrop_IsAGap_WithBothAveragesAndCounts()
    {
        var gap = Assert.Single(NutrientGaps.For(Diary(8m, 4m), Today, Local));

        Assert.Equal(new NutrientGap(GapNutrient.Fibre, 8m, 4m, 6, 4), gap);
    }

    [Theory]
    [InlineData(10, 7, true)]
    [InlineData(10, 8, false)]
    [InlineData(10, 7.5, false)]
    public void Threshold_IsThreeQuartersOfBefore(int before, double lastWeek, bool gap)
    {
        var found = NutrientGaps.For(Diary(before, (decimal)lastWeek), Today, Local);

        Assert.Equal(gap, found.Count == 1);
    }

    [Theory]
    [InlineData(5, 4)]
    [InlineData(6, 3)]
    public void TooFewMeals_OnEitherSide_NoGap(int mealsBefore, int mealsLastWeek)
    {
        Assert.Empty(NutrientGaps.For(Diary(8m, 2m, mealsBefore, mealsLastWeek), Today, Local));
    }

    [Fact]
    public void MealsWithoutValues_AreNotCounted()
    {
        var entries = Diary(8m, 2m, mealsLastWeek: 3);
        entries.Add(Meal(On(12, 5), null));
        entries.Add(Meal(On(12, 6), null));

        Assert.Empty(NutrientGaps.For(entries, Today, Local));
    }

    [Fact]
    public void PhaseStartedThisWeek_HasNoCompletedWeek_NoGap()
    {
        List<DiaryEntry> entries = [Phase(On(12, 7, 8), DietPhase.Avoidance)];
        entries.AddRange(Enumerable.Range(0, 6).Select(i => Meal(On(11, 20 + i), 8m)));
        entries.AddRange(Enumerable.Range(0, 4).Select(i => Meal(On(11, 30).AddDays(i), 1m)));

        Assert.Empty(NutrientGaps.For(entries, Today, Local));
    }

    [Fact]
    public void LastWeek_IsTheCompletedWeek_TodayDoesNotCount()
    {
        var entries = Diary(8m, 4m);
        // Today's and yesterday's meals are rich: the answer stays the same all week.
        entries.AddRange(Enumerable.Range(0, 5).Select(_ => Meal(On(12, 7), 20m)));

        _ = Assert.Single(NutrientGaps.For(entries, Today, Local));
    }

    [Fact]
    public void TestingAndLongTerm_CompareWithTheTimeBeforeAvoidance()
    {
        var entries = Diary(8m, 4m);
        // Testing started on Wednesday; counting from it would leave no completed week.
        entries.Add(Phase(On(12, 2, 8), DietPhase.Testing));

        Assert.Equal(On(11, 30, 8), NutrientGaps.DietStart(entries));
        Assert.Equal(8m, Assert.Single(NutrientGaps.For(entries, Today, Local)).Before);
    }

    [Fact]
    public void DietStart_BeginsAfterAnEndedOrOtherDiet()
    {
        List<DiaryEntry> entries =
        [
            Phase(On(10, 1), DietPhase.Avoidance, EliminationDiet.Histamine),
            Phase(On(10, 20), DietPhase.None, EliminationDiet.Histamine),
            Phase(On(11, 1), DietPhase.Avoidance, EliminationDiet.Histamine),
            Phase(On(11, 10), DietPhase.Avoidance),
            Phase(On(11, 25), DietPhase.Testing),
        ];

        Assert.Equal(On(11, 10), NutrientGaps.DietStart(entries));
        Assert.Null(NutrientGaps.DietStart([.. entries, Phase(On(12, 1), DietPhase.None)]));
    }

    [Fact]
    public void SameInput_SameOutput()
    {
        var entries = Diary(8m, 4m);

        Assert.Equal(NutrientGaps.For(entries, Today, Local), NutrientGaps.For(entries.AsEnumerable().Reverse(), Today, Local));
    }

    private static (string, string, Verdict, bool, MealNutrition?) Recipe(string id, Verdict verdict, decimal? fibre, bool @unchecked = false) =>
        (id, "Rezept " + id, verdict, @unchecked, fibre is { } f ? new MealNutrition(new Nutrients(400, 10, 2, 40, 4, f, 15, 1)) : null);

    [Fact]
    public void Recipes_GreenBeforeYellow_NeverRed_AboveTheThreshold_AtMostThree()
    {
        var picked = GapRecipes.Pick(
        [
            Recipe("a", Verdict.Yellow, 12m),
            Recipe("b", Verdict.Green, 5m),
            Recipe("c", Verdict.Red, 20m),
            Recipe("d", Verdict.Green, 3.7m),
            Recipe("e", Verdict.Green, 9m),
            Recipe("f", Verdict.Yellow, 6m),
            Recipe("g", Verdict.Green, null),
        ], GapNutrient.Fibre);

        Assert.Equal(["e", "b", "a"], picked.Select(r => r.Id));
        Assert.Equal(9m, picked[0].Amount);
    }

    [Fact]
    public void Recipes_AdaptedBeforeUnchecked_EvenWithLess()
    {
        var picked = GapRecipes.Pick(
        [
            Recipe("u", Verdict.Yellow, 15m, @unchecked: true),
            Recipe("a", Verdict.Yellow, 6m),
            Recipe("g", Verdict.Green, 5m),
        ], GapNutrient.Fibre);

        Assert.Equal(["g", "a", "u"], picked.Select(r => r.Id));
        Assert.Equal([false, false, true], picked.Select(r => r.Unchecked));
    }

    [Fact]
    public void Recipes_TiesByTitle_NoneWhenNothingFits()
    {
        var picked = GapRecipes.Pick([Recipe("z", Verdict.Green, 5m), Recipe("y", Verdict.Green, 5m)], GapNutrient.Fibre);

        Assert.Equal(["y", "z"], picked.Select(r => r.Id));
        Assert.Empty(GapRecipes.Pick([Recipe("x", Verdict.Green, 1m)], GapNutrient.Fibre));
    }

    [Fact]
    public void Calcium_IsAGapOfItsOwn_AfterFibre()
    {
        List<DiaryEntry> entries = [Phase(On(11, 30, 8), DietPhase.Avoidance)];
        entries.AddRange(Enumerable.Range(0, 6).Select(i => Meal(On(11, 10 + i), 8m, 400m)));
        entries.AddRange(Enumerable.Range(0, 4).Select(i => Meal(On(11, 30).AddDays(i), 4m, 150m)));

        Assert.Equal(
            [new NutrientGap(GapNutrient.Fibre, 8m, 4m, 6, 4), new NutrientGap(GapNutrient.Calcium, 400m, 150m, 6, 4)],
            NutrientGaps.For(entries, Today, Local));
    }

    [Fact]
    public void MealsWithoutCalcium_DoNotCountForCalcium_ButDoForFibre()
    {
        List<DiaryEntry> entries = [Phase(On(11, 30, 8), DietPhase.Avoidance)];
        entries.AddRange(Enumerable.Range(0, 6).Select(i => Meal(On(11, 10 + i), 8m, i < 3 ? 400m : null)));
        entries.AddRange(Enumerable.Range(0, 4).Select(i => Meal(On(11, 30).AddDays(i), 4m, 100m)));

        var gap = Assert.Single(NutrientGaps.For(entries, Today, Local));
        Assert.Equal(GapNutrient.Fibre, gap.Nutrient);
    }

    [Fact]
    public void Recipes_ForCalcium_NeedTheReferenceShare_AndAKnownValue()
    {
        static (string, string, Verdict, bool, MealNutrition?) Dish(string id, decimal? calcium)
        {
            return (id, "Rezept " + id, Verdict.Green, false, new MealNutrition(new Nutrients(400, 10, 2, 40, 4, 1, 15, 1, calcium)));
        }

        var picked = GapRecipes.Pick([Dish("a", 310m), Dish("b", 119m), Dish("c", null), Dish("d", 120m)], GapNutrient.Calcium);

        Assert.Equal(["a", "d"], picked.Select(r => r.Id));
    }

    [Fact]
    public void PhotoEstimates_NeitherMakeNorHideAGap()
    {
        var guess = Meal(On(12, 2), 50m);
        var span = new NutrientSpan(guess.Nutrition!.Values, guess.Nutrition.Values);
        var entries = Diary(8m, 4m).Append(guess with { Nutrition = guess.Nutrition with { Estimate = span } });

        Assert.Equal(new NutrientGap(GapNutrient.Fibre, 8m, 4m, 6, 4), Assert.Single(NutrientGaps.For(entries, Today, Local)));
    }
}
