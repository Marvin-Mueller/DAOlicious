namespace DAOlicious.Domain.Tests;

/// <summary>
/// Day marks on test days and start suggestions of a histamine test
/// (docs/features/reintroduction.md, stage 4).
/// </summary>
public sealed class ReintroductionDayCheckTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 2, 8, 0, 0, TimeSpan.Zero);

    private static readonly DiaryEntry Test = new("t1", "kim", Start, DiaryKind.Test, Title: "Tomate", DayGrams: [20, 40, 60]);

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);

    private static DiaryEntry TestMeal(int day, string? testId = "t1") =>
        new($"m{day}", "kim", Start.AddDays(day - 1).AddHours(4), DiaryKind.Meal, Title: "Tomate", IsTest: true, TestId: testId);

    private static DiaryEntry Mark(int day, DayFactors factors) =>
        new($"d{day}", "kim", Start.AddDays(day - 1).AddHours(4), DiaryKind.DayMark, Factors: factors);

    [Fact]
    public void MarkedDays_NamesTheTestDayWithItsFactors()
    {
        var marks = ReintroductionDayCheck.MarkedDays(Test, [Test, TestMeal(1), TestMeal(2), Mark(2, DayFactors.Alcohol | DayFactors.Stress)], Day);

        Assert.Equal([new TestDayMark(2, DayFactors.Alcohol | DayFactors.Stress)], marks);
    }

    [Fact]
    public void MarkedDays_ComplaintOnAMarkedNextDay_CountsForTheTestDay()
    {
        var meal = TestMeal(1) with { At = Start.AddHours(14) };
        var complaint = new DiaryEntry("c1", "kim", Start.AddHours(17), DiaryKind.Complaint, Strength: 1);
        var mark = new DiaryEntry("d2", "kim", Start.AddDays(1).AddHours(4), DiaryKind.DayMark, Factors: DayFactors.Period);

        Assert.Equal([new TestDayMark(1, DayFactors.Period)], ReintroductionDayCheck.MarkedDays(Test, [Test, meal, complaint, mark], Day));
    }

    [Fact]
    public void MarkedDays_MarksOnOtherDaysOrOtherTests_DoNotCount()
    {
        var entries = new[] { Test, TestMeal(1), TestMeal(2, "other") with { At = Start.AddDays(1) }, Mark(2, DayFactors.Alcohol), Mark(5, DayFactors.Sick) };

        Assert.Empty(ReintroductionDayCheck.MarkedDays(Test, entries, Day));
    }

    [Fact]
    public void MarkedDays_NoMarks_Empty() =>
        Assert.Empty(ReintroductionDayCheck.MarkedDays(Test, [Test, TestMeal(1)], Day));

    [Fact]
    public void StartSuggestions_RefusedFirst_ThenHints_ThenHandMarkedTestMeals_WithoutRepeats()
    {
        var settings = new IntoleranceSettings(true, false, true) { NotTolerated = ["Tomate"] };
        var marked = new DiaryEntry("m1", "kim", Start, DiaryKind.Meal, Title: "Spinat", IsTest: true);
        var again = new DiaryEntry("m2", "kim", Start, DiaryKind.Meal, Title: "parmesan", IsTest: true);

        var suggestions = ReintroductionDayCheck.StartSuggestions(settings, ["Parmesan", "tomate"], [marked, again]);

        Assert.Equal(["Tomate", "Parmesan", "Spinat"], suggestions);
    }

    [Fact]
    public void StartSuggestions_LeavesOutTestMealsOfAGuidedTestAndFoodsWithAResult()
    {
        var settings = new IntoleranceSettings(true, false, true);
        var guided = TestMeal(1);
        var hand = new DiaryEntry("m9", "kim", Start, DiaryKind.Meal, Title: "Avocado", IsTest: true);
        var done = new DiaryEntry("t2", "kim", Start, DiaryKind.Test, Title: "Avocado", DayGrams: [20, 40, 60], Outcome: TestOutcome.Tolerated, ResultAt: Start.AddDays(6));

        Assert.Empty(ReintroductionDayCheck.StartSuggestions(settings, [], [guided, hand, done]));
        Assert.Empty(ReintroductionDayCheck.StartSuggestions(settings, [], [hand with { Title = "Avokado" }, done]));
    }
}
