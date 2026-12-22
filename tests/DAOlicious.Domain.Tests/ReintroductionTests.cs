namespace DAOlicious.Domain.Tests;

/// <summary>
/// Guided reintroduction (docs/features/reintroduction.md, stage 1): three test days in rising
/// amounts, a day check after each, medium or strong complaints stop, then a pause.
/// </summary>
public sealed class ReintroductionTests
{
    private static readonly TimeSpan Zone = TimeSpan.FromHours(1);
    private static readonly DateOnly Monday = new(2026, 11, 2);

    private static DateTimeOffset At(int day, int hour = 12) => new(Monday.AddDays(day).ToDateTime(new TimeOnly(hour, 0)), Zone);

    private static DateOnly LocalDate(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(Zone).DateTime);

    private static DiaryEntry Test(int day = 0, DateTimeOffset? ended = null) =>
        new("t1", "kim", At(day, 8), DiaryKind.Test, Title: "Milch", TestGroup: FodmapGroup.Lactose, DayGrams: [125, 250, 375], EndedAt: ended);

    private static DiaryEntry Eaten(string id, int day) =>
        new(id, "kim", At(day), DiaryKind.Meal, Title: "Milch", Foods: [new DiaryFood("Milch", Grams: 125)], IsTest: true, TestGroup: FodmapGroup.Lactose, TestId: "t1");

    private static DiaryEntry Fine(string id, int day) => new(id, "kim", At(day, 20), DiaryKind.NoComplaints);

    private static DiaryEntry Complaint(string id, int day, int strength) =>
        new(id, "kim", At(day, 15), DiaryKind.Complaint, Complaints: Complaints.Bloating, Strength: strength);

    private static RunningTest? Current(int today, params DiaryEntry[] entries) => Reintroduction.Current(entries, Monday.AddDays(today), LocalDate);

    [Fact]
    public void NoTest_NothingRuns() => Assert.Null(Current(0, Eaten("m1", 0)));

    [Fact]
    public void StartedToday_AsksToEatTheFirstAmount()
    {
        var test = Current(0, Test());

        Assert.NotNull(test);
        Assert.Equal(TestStep.Eat, test.Step);
        Assert.Equal((1, 125), (test.Day, test.Grams));
        Assert.Equal([TestDayState.Due, TestDayState.Planned, TestDayState.Planned], test.Days.Select(d => d.State));
    }

    [Fact]
    public void StartedForTomorrow_Waits() => Assert.Equal(TestStep.Waiting, Current(-1, Test())?.Step);

    [Fact]
    public void EatenWithoutCheck_BlocksTheNextAmount_EvenTheNextDay()
    {
        var today = Current(0, Test(), Eaten("m1", 0));
        var tomorrow = Current(1, Test(), Eaten("m1", 0));

        Assert.Equal(TestStep.Check, today?.Step);
        Assert.Equal(TestStep.Check, tomorrow?.Step);
        Assert.Equal(TestDayState.Open, tomorrow?.Days[0].State);
    }

    [Fact]
    public void CheckedFine_NextAmountTomorrow_ThenDue()
    {
        var today = Current(0, Test(), Eaten("m1", 0), Fine("f1", 0));
        var tomorrow = Current(1, Test(), Eaten("m1", 0), Fine("f1", 0));

        Assert.Equal((TestStep.Tomorrow, 2, 250), (today!.Step, today.Day, today.Grams));
        Assert.Equal([TestDayState.NoComplaints, TestDayState.Planned, TestDayState.Planned], today.Days.Select(d => d.State));
        Assert.Equal((TestStep.Eat, 2, 250), (tomorrow!.Step, tomorrow.Day, tomorrow.Grams));
        Assert.Equal(
            [new TestDay(1, 125, TestDayState.NoComplaints), new TestDay(2, 250, TestDayState.Due), new TestDay(3, 375, TestDayState.Planned)],
            tomorrow.Days);
    }

    [Fact]
    public void MildComplaints_AnswerTheCheck_AndTheTestGoesOn()
    {
        var test = Current(1, Test(), Eaten("m1", 0), Complaint("c1", 0, 1));

        Assert.Equal(TestStep.Eat, test?.Step);
        Assert.Equal(TestDayState.Mild, test?.Days[0].State);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void MediumOrStrongComplaints_StopTheTest_AndThePauseStarts(int strength)
    {
        var test = Current(2, Test(), Eaten("m1", 0), Fine("f1", 0), Eaten("m2", 1), Complaint("c1", 1, strength));

        Assert.NotNull(test);
        Assert.Equal(TestStep.Pause, test.Step);
        Assert.True(test.StoppedEarly);
        Assert.Equal(2, test.Day);
        Assert.Equal(Monday.AddDays(1 + Reintroduction.PauseDays), test.PauseUntil);
        Assert.Equal([TestDayState.NoComplaints, TestDayState.Stopped, TestDayState.Skipped], test.Days.Select(d => d.State));
    }

    [Fact]
    public void ComplaintsLaterThanTheWindow_DoNotAnswerTheCheck()
    {
        var late = new DiaryEntry("c1", "kim", At(0).Add(DiaryPatterns.Window).AddMinutes(1), DiaryKind.Complaint, Complaints: Complaints.Stomach, Strength: 3);

        Assert.Equal(TestStep.Check, Current(1, Test(), Eaten("m1", 0), late)?.Step);
    }

    [Fact]
    public void ThreeGoodDays_Pause_ThenTheTestIsOver()
    {
        DiaryEntry[] entries = [Test(), Eaten("m1", 0), Fine("f1", 0), Eaten("m2", 1), Fine("f2", 1), Eaten("m3", 2), Fine("f3", 2)];

        var pause = Current(2 + Reintroduction.PauseDays, entries);

        Assert.Equal(TestStep.Pause, pause?.Step);
        Assert.False(pause?.StoppedEarly);
        Assert.Null(Current(3 + Reintroduction.PauseDays, entries));
    }

    [Fact]
    public void SkippedDays_DoNotCount_TheTestWaits()
    {
        var test = Current(4, Test(), Eaten("m1", 0), Fine("f1", 0));

        Assert.Equal((TestStep.Eat, 2), (test!.Step, test.Day));
    }

    [Fact]
    public void WithoutATestMealForAWeek_TheTestEnds()
    {
        Assert.NotNull(Current(Reintroduction.AbandonDays, Test(), Eaten("m1", 0), Fine("f1", 0)));
        Assert.Null(Current(Reintroduction.AbandonDays + 1, Test(), Eaten("m1", 0), Fine("f1", 0)));
    }

    [Fact]
    public void EndedTest_NoLongerRuns() => Assert.Null(Current(0, Test(ended: At(0, 9))));

    [Fact]
    public void MealsOfAnotherTest_DoNotCount()
    {
        var other = Eaten("m1", 0) with { TestId = "t0" };

        Assert.Equal(TestStep.Eat, Current(0, Test(), other)?.Step);
    }

    [Fact]
    public void Amounts_RiseOnceTwiceThreeTimes() => Assert.Equal([75, 150, 225], Reintroduction.Amounts(75));

    [Theory]
    [InlineData(new[] { 125, 250, 375 }, true)]
    [InlineData(new[] { 1, 2, ToleratedAmounts.MaxGrams }, true)]
    [InlineData(new[] { 125, 250 }, false)]
    [InlineData(new[] { 0, 250, 375 }, false)]
    [InlineData(new[] { 125, 250, 5001 }, false)]
    public void ValidAmounts_NeedOnePerDayInRange(int[] grams, bool valid) => Assert.Equal(valid, Reintroduction.ValidAmounts(grams));

    [Fact]
    public void Offered_NeverAFoodWithAnAllergenOrDietTraitThePersonAvoids()
    {
        var milkAllergy = IntoleranceSettings.Default with { Avoid = FoodTraits.Milk | FoodTraits.Gluten };
        var vegan = IntoleranceSettings.Default with { Diet = Diet.Vegan };

        Assert.DoesNotContain(Reintroduction.Offered(milkAllergy), f => f.Name is "Milch" or "Joghurt" or "Brot");
        Assert.DoesNotContain(Reintroduction.Offered(vegan), f => f.Name is "Milch" or "Joghurt" or "Honig");
        Assert.Contains(Reintroduction.Offered(vegan), f => f.Name == "Mango");
        Assert.Null(Reintroduction.Find(milkAllergy, FodmapGroup.Lactose, "Milch"));
        Assert.NotNull(Reintroduction.Find(IntoleranceSettings.Default, FodmapGroup.Lactose, " milch "));
    }

    [Fact]
    public void Offered_FodmapTraitsThemselvesDoNotBlock()
    {
        var avoidingAll = FodmapPhases.AvoidAll(IntoleranceSettings.Default);

        Assert.Equal(Reintroduction.Foods.Count, Reintroduction.Offered(avoidingAll).Count);
        Assert.All(FodmapPhases.Groups, g => Assert.Contains(Reintroduction.Foods, f => f.Group == g));
    }

    [Fact]
    public void TestEntry_IsValidOnlyWithFoodKnownGroupAndThreeAmounts()
    {
        Assert.True(Test().IsValid);
        Assert.False((Test() with { DayGrams = [125] }).IsValid);
        Assert.True((Test() with { TestGroup = FodmapGroup.None }).IsValid); // a histamine test (stage 3)
        Assert.False((Test() with { TestGroup = (FodmapGroup)99 }).IsValid);
        Assert.False((Test() with { Title = " " }).IsValid);
    }

    [Fact]
    public void TheStrongestComplaintDecides()
    {
        var test = Current(0, Test(), Eaten("m1", 0), Complaint("c1", 0, 1), Complaint("c2", 0, 3));

        Assert.Equal(TestDayState.Stopped, test?.Days[0].State);
    }

    [Fact]
    public void ComplaintsAtBothEndsOfTheWindow_AnswerTheCheck()
    {
        var meal = Eaten("m1", 0);

        Assert.Equal(TestDayState.Mild, Current(0, Test(), meal, Complaint("c1", 0, 1) with { At = meal.At })?.Days[0].State);
        Assert.Equal(TestDayState.Mild, Current(0, Test(), meal, Complaint("c1", 0, 1) with { At = meal.At + DiaryPatterns.Window })?.Days[0].State);
    }

    [Fact]
    public void AfterAnEndedTest_TheNewestTestRuns()
    {
        var earlier = Test(-10, ended: At(-8)) with { Id = "t0" };

        Assert.Equal("t1", Current(0, earlier, Test())?.Test.Id);
    }

    [Fact]
    public void Foods_AreTheOnesOfTheLeaflet_WithTheirFirstAmount() =>
        Assert.Equal(
            [
                (FodmapGroup.Fructose, "Mango", 75),
                (FodmapGroup.Fructose, "Honig", 7),
                (FodmapGroup.Lactose, "Milch", 125),
                (FodmapGroup.Lactose, "Joghurt", 125),
                (FodmapGroup.Sorbitol, "Avocado", 40),
                (FodmapGroup.Mannitol, "Süsskartoffel", 100),
                (FodmapGroup.Mannitol, "Blumenkohl", 60),
                (FodmapGroup.Gos, "Kichererbsen", 80),
                (FodmapGroup.Fructans, "Brot", 35),
                (FodmapGroup.Fructans, "Zwiebel", 10),
            ],
            Reintroduction.Foods.Select(f => (f.Group, f.Name, f.FirstDayGrams)));

    [Fact]
    public void Find_NeedsTheFoodInItsOwnGroup()
    {
        Assert.Null(Reintroduction.Find(IntoleranceSettings.Default, FodmapGroup.Fructose, "Milch"));
        Assert.Null(Reintroduction.Find(IntoleranceSettings.Default, FodmapGroup.Lactose, "Mango"));
    }
}
