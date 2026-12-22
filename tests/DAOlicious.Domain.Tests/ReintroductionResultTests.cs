namespace DAOlicious.Domain.Tests;

/// <summary>
/// The result of a guided test (docs/features/reintroduction.md, stage 2): which choices fit what
/// happened, and what each writes into the settings and how "Rückgängig" takes it back.
/// </summary>
public sealed class ReintroductionResultTests
{
    private static readonly IntoleranceSettings Testing = FodmapPhases.AvoidAll(new IntoleranceSettings(false, true, true, AvoidLowLactose: true));

    private static DiaryEntry Entry(FodmapGroup group = FodmapGroup.Lactose, string food = "Milch", TestOutcome outcome = TestOutcome.None, int? grams = null) =>
        new("t1", "kim", DateTimeOffset.UnixEpoch, DiaryKind.Test, Title: food, TestGroup: group, DayGrams: [125, 250, 375], Outcome: outcome, ResultGrams: grams);

    private static readonly int[] Grams = [125, 250, 375];

    private static RunningTest Pause(params TestDayState[] states) => Pause(Entry(), states);

    private static RunningTest Pause(DiaryEntry entry, params TestDayState[] states) =>
        new(entry, [.. Grams.Select((g, i) => new TestDay(i + 1, g, i < states.Length ? states[i] : TestDayState.Skipped))], TestStep.Pause, states.Length, DateTimeOffset.UnixEpoch, new DateOnly(2026, 11, 5));

    [Fact]
    public void AllDaysWell_SuggestsTolerated_AlsoUpToTheLastAmount()
    {
        var choices = ReintroductionResult.Choices(Pause(TestDayState.NoComplaints, TestDayState.Mild, TestDayState.NoComplaints), Testing);

        Assert.Equal([new TestChoice(TestOutcome.Tolerated), new TestChoice(TestOutcome.UpTo, 375), new TestChoice(TestOutcome.Retest)], choices);
    }

    [Theory]
    [InlineData(2, 125)]
    [InlineData(3, 250)]
    public void StoppedLater_SuggestsUpToTheLastGoodAmount(int day, int grams)
    {
        var states = Enumerable.Repeat(TestDayState.NoComplaints, day - 1).Append(TestDayState.Stopped).ToArray();

        var choices = ReintroductionResult.Choices(Pause(states), Testing);

        Assert.Equal(
            [new TestChoice(TestOutcome.UpTo, grams), new TestChoice(TestOutcome.SmallAmounts), new TestChoice(TestOutcome.NotTolerated), new TestChoice(TestOutcome.Retest)],
            choices);
    }

    [Fact]
    public void StoppedOnDayOne_SuggestsNotTolerated() =>
        Assert.Equal(
            [new TestChoice(TestOutcome.NotTolerated), new TestChoice(TestOutcome.Retest)],
            ReintroductionResult.Choices(Pause(TestDayState.Stopped), Testing));

    [Fact]
    public void MarkedTestDay_SuggestsTestingAgainFirst_KeepsTheOtherChoices() =>
        Assert.Equal(
            [new TestChoice(TestOutcome.Retest), new TestChoice(TestOutcome.Tolerated), new TestChoice(TestOutcome.UpTo, 375)],
            ReintroductionResult.Choices(Pause(TestDayState.NoComplaints, TestDayState.NoComplaints, TestDayState.NoComplaints), Testing, marked: true));

    [Fact]
    public void OutsideThePause_NoChoices()
    {
        var running = Pause(TestDayState.NoComplaints) with { Step = TestStep.Eat };

        Assert.Empty(ReintroductionResult.Choices(running, Testing));
    }

    [Theory]
    [InlineData(FodmapGroup.Fructose, true)]
    [InlineData(FodmapGroup.Sorbitol, true)]
    [InlineData(FodmapGroup.Fructans, true)]
    [InlineData(FodmapGroup.Mannitol, false)]
    [InlineData(FodmapGroup.Gos, false)]
    [InlineData(FodmapGroup.Lactose, true)]
    public void SmallAmounts_OnlyForDosableGroupsAndLactose(FodmapGroup group, bool offered) =>
        Assert.Equal(offered, ReintroductionResult.OffersSmallAmounts(group, Testing));

    [Fact]
    public void SmallAmounts_NotOfferedWhenAlreadySet()
    {
        Assert.False(ReintroductionResult.OffersSmallAmounts(FodmapGroup.Lactose, Testing with { AvoidLowLactose = false }));
        Assert.False(ReintroductionResult.OffersSmallAmounts(FodmapGroup.Fructose, Testing with { SmallAmountsFine = FoodTraits.Fructose }));
    }

    [Fact]
    public void Fits_OnlyAChoiceOfTheTest()
    {
        var stoppedOnDayOne = Pause(TestDayState.Stopped);

        Assert.True(ReintroductionResult.Fits(stoppedOnDayOne, Testing, new TestChoice(TestOutcome.NotTolerated)));
        Assert.False(ReintroductionResult.Fits(stoppedOnDayOne, Testing, new TestChoice(TestOutcome.Tolerated)));
        Assert.False(ReintroductionResult.Fits(Pause(TestDayState.NoComplaints, TestDayState.Stopped), Testing, new TestChoice(TestOutcome.UpTo, 5000)));
    }

    [Fact]
    public void Tolerated_StopsAvoidingTheGroup_AndUndoBringsItBack()
    {
        var fructose = Entry(FodmapGroup.Fructose, "Mango");

        var after = ReintroductionResult.Apply(Testing, fructose, new TestChoice(TestOutcome.Tolerated));

        Assert.False(FodmapPhases.Avoids(after, FodmapGroup.Fructose));
        Assert.Equal(Testing, ReintroductionResult.Undo(after, fructose with { Outcome = TestOutcome.Tolerated }));
    }

    [Fact]
    public void UpTo_PutsTheFoodWithItsAmountOnTheList_TheGroupStaysAvoided()
    {
        var after = ReintroductionResult.Apply(Testing, Entry(), new TestChoice(TestOutcome.UpTo, 250));

        Assert.True(after.LactoseActive);
        Assert.True(after.Tolerates("Milch", 200));
        Assert.False(after.Tolerates("Milch", 300));
        Assert.False(after.Tolerates("Joghurt", 100));
        var undone = ReintroductionResult.Undo(after, Entry(outcome: TestOutcome.UpTo, grams: 250));
        Assert.Null(undone.Tolerated);
        Assert.Null(undone.ToleratedUpTo);
    }

    [Fact]
    public void SmallAmounts_Lactose_LowLactoseFoodsCountAsFine()
    {
        var after = ReintroductionResult.Apply(Testing, Entry(), new TestChoice(TestOutcome.SmallAmounts));

        Assert.False(after.AvoidLowLactose);
        Assert.True(after.LactoseActive);
        Assert.Equal(Testing, ReintroductionResult.Undo(after, Entry(outcome: TestOutcome.SmallAmounts)));
    }

    [Fact]
    public void SmallAmounts_DosableGroup_SetsSmallAmountsFine()
    {
        var fructans = Entry(FodmapGroup.Fructans, "Zwiebel");

        var after = ReintroductionResult.Apply(Testing, fructans, new TestChoice(TestOutcome.SmallAmounts));

        Assert.Equal(FoodTraits.Fructans, after.SmallAmountsFine);
        Assert.True(FodmapPhases.Avoids(after, FodmapGroup.Fructans));
        Assert.Equal(FoodTraits.None, ReintroductionResult.Undo(after, fructans with { Outcome = TestOutcome.SmallAmounts }).SmallAmountsFine);
    }

    [Theory]
    [InlineData(TestOutcome.NotTolerated)]
    [InlineData(TestOutcome.Retest)]
    public void NotToleratedOrRetest_KeepTheTestPhaseSettings(TestOutcome outcome)
    {
        var after = ReintroductionResult.Apply(Testing, Entry(), new TestChoice(outcome));

        Assert.Equal(Testing, after);
        Assert.Equal(Testing, ReintroductionResult.Undo(after, Entry(outcome: outcome)));
    }

    [Fact]
    public void Finished_LatestResultPerGroup_InGroupOrder()
    {
        static DiaryEntry Done(string id, FodmapGroup group, string food, TestOutcome outcome, int day, int? grams = null)
        {
            return Entry(group, food, outcome, grams) with { Id = id, ResultAt = DateTimeOffset.UnixEpoch.AddDays(day) };
        }

        var finished = ReintroductionResult.Finished(
        [
            Done("a", FodmapGroup.Lactose, "Milch", TestOutcome.NotTolerated, 1),
            Done("b", FodmapGroup.Lactose, "Joghurt", TestOutcome.UpTo, 9, 250),
            Done("c", FodmapGroup.Fructose, "Mango", TestOutcome.Tolerated, 3),
            Entry(FodmapGroup.Sorbitol, "Avocado"),
        ]);

        Assert.Equal(
            [(FodmapGroup.Fructose, "Mango", TestOutcome.Tolerated, null), (FodmapGroup.Lactose, "Joghurt", TestOutcome.UpTo, 250)],
            finished.Select(f => (f.Group, f.Food, f.Outcome, f.Grams)));
    }

    [Fact]
    public void UpTo_UndoRestoresTheAmountTheFoodHadBefore()
    {
        var before = ToleratedAmounts.Add(Testing, "Milch", 200);
        var test = Entry();

        var after = ReintroductionResult.Apply(before, test, new TestChoice(TestOutcome.UpTo, 125));
        var undone = ReintroductionResult.Undo(after, test with { Outcome = TestOutcome.UpTo, ResultGrams = 125, Prior = ReintroductionResult.Prior(before, test) });

        Assert.Equal(["Milch"], undone.Tolerated);
        Assert.Equal(200, undone.ToleratedUpTo?["Milch"]);
    }

    [Fact]
    public void UpTo_UndoKeepsAFoodListedWithoutAmount()
    {
        var before = Testing with { Tolerated = ["Milch"] };
        var test = Entry();

        var after = ReintroductionResult.Apply(before, test, new TestChoice(TestOutcome.UpTo, 125));
        var undone = ReintroductionResult.Undo(after, test with { Outcome = TestOutcome.UpTo, Prior = ReintroductionResult.Prior(before, test) });

        Assert.Equal(["Milch"], undone.Tolerated);
        Assert.Null(undone.ToleratedUpTo);
    }

    [Theory]
    [InlineData(TestOutcome.Tolerated)]
    [InlineData(TestOutcome.NotTolerated)]
    public void Undo_RestoresTheGroupStateFromBeforeTheResult(TestOutcome outcome)
    {
        var allowed = FodmapPhases.WithResult(Testing, FodmapGroup.Fructose, tolerated: true);
        var test = Entry(FodmapGroup.Fructose, "Mango");

        var after = ReintroductionResult.Apply(allowed, test, new TestChoice(outcome));
        var undone = ReintroductionResult.Undo(after, test with { Outcome = outcome, Prior = ReintroductionResult.Prior(allowed, test) });

        Assert.Equal(allowed, undone);
    }

    [Fact]
    public void NoUpTo_ForAFoodOnTheDoesNotTolerateList()
    {
        var settings = Testing with { NotTolerated = ["Milch"] };

        var choices = ReintroductionResult.Choices(Pause(TestDayState.NoComplaints, TestDayState.Stopped), settings);

        Assert.DoesNotContain(choices, c => c.Outcome == TestOutcome.UpTo);
        Assert.Contains(new TestChoice(TestOutcome.NotTolerated), choices);
    }

    [Fact]
    public void Finished_OnlySinceTheLatestAvoidanceStart()
    {
        var old = Entry(FodmapGroup.Fructose, "Mango", TestOutcome.Tolerated) with { ResultAt = DateTimeOffset.UnixEpoch.AddDays(5) };
        var restart = new DiaryEntry("p", "kim", DateTimeOffset.UnixEpoch.AddDays(10), DiaryKind.Phase, Phase: DietPhase.Avoidance, Diet: EliminationDiet.LowFodmap);

        _ = Assert.Single(ReintroductionResult.Finished([old]));
        Assert.Empty(ReintroductionResult.Finished([old, restart]));
    }

    [Theory]
    [InlineData(TestOutcome.Tolerated, false, true)]
    [InlineData(TestOutcome.Tolerated, true, false)]
    [InlineData(TestOutcome.UpTo, true, true)]
    [InlineData(TestOutcome.NotTolerated, true, true)]
    [InlineData(TestOutcome.NotTolerated, false, false)]
    [InlineData(TestOutcome.Retest, true, false)]
    public void Agrees_OnlyARealResultThatMatchesTheGroupState(TestOutcome outcome, bool avoided, bool agrees) =>
        Assert.Equal(agrees, ReintroductionResult.Agrees(new FinishedTest(FodmapGroup.Fructose, "Mango", outcome, null, DateTimeOffset.UnixEpoch), avoided));

    [Fact]
    public void Prior_OfAFoodOnNoList_IsOnlyTheGroupState() =>
        Assert.Equal(new TestPrior(Avoided: true), ReintroductionResult.Prior(Testing, Entry()));

    [Fact]
    public void Prior_FindsTheFoodAmongOthers_WithoutTakingTheirAmount()
    {
        var settings = Testing with
        {
            Tolerated = ["Reis", "milch"],
            ToleratedUpTo = new Dictionary<string, int> { ["Reis"] = 100 },
            NotTolerated = ["Mango", "MILCH"],
        };

        Assert.Equal(new TestPrior(Avoided: true, Listed: true, Grams: null, Refused: true), ReintroductionResult.Prior(settings, Entry()));
    }

    [Fact]
    public void UpTo_UndoKeepsTheOtherToleratedFoods()
    {
        var before = Testing with { Tolerated = ["Reis", "Milch"] };
        var test = Entry();

        var after = ReintroductionResult.Apply(before, test, new TestChoice(TestOutcome.UpTo, 125));
        var undone = ReintroductionResult.Undo(after, test with { Outcome = TestOutcome.UpTo, Prior = ReintroductionResult.Prior(before, test) });

        Assert.Equal(["Reis", "Milch"], undone.Tolerated);
    }

    [Theory]
    [InlineData(FodmapGroup.None, TestOutcome.Tolerated, null)]
    [InlineData(FodmapGroup.None, TestOutcome.UpTo, 125)]
    [InlineData(FodmapGroup.Lactose, TestOutcome.UpTo, 125)]
    public void ATestWithoutAFoodName_PutsNothingOnTheLists(FodmapGroup group, TestOutcome outcome, int? grams)
    {
        var test = Entry(group) with { Title = null };

        var after = ReintroductionResult.Apply(Testing, test, new TestChoice(outcome, grams));
        var undone = ReintroductionResult.Undo(Testing, test with { Outcome = outcome, Prior = new TestPrior(Avoided: true, Listed: true, Refused: true) });

        Assert.Empty(after.Tolerated ?? []);
        Assert.Empty(undone.Tolerated ?? []);
        Assert.Empty(undone.NotTolerated ?? []);
    }

    [Fact]
    public void Agrees_NeverWithAnUnknownResult() =>
        Assert.False(ReintroductionResult.Agrees(new FinishedTest(FodmapGroup.Fructose, "Mango", (TestOutcome)99, null, DateTimeOffset.UnixEpoch), avoided: true));
}
