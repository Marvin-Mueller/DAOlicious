namespace DAOlicious.Domain.Tests;

/// <summary>
/// Histamine tests with a typed food (docs/features/reintroduction.md, stage 3): which foods may be
/// tested, which results fit, what each writes onto the person's own lists and how "Rückgängig"
/// takes it back.
/// </summary>
public sealed class ReintroductionFoodResultTests
{
    private static readonly IntoleranceSettings Histamine = new(true, false, true);

    private static readonly int[] Grams = [10, 20, 30];

    private static DiaryEntry Entry(string food = "Parmesan", TestOutcome outcome = TestOutcome.None, int? grams = null, TestPrior? prior = null) =>
        new("t1", "kim", DateTimeOffset.UnixEpoch, DiaryKind.Test, Title: food, DayGrams: Grams, Outcome: outcome, ResultGrams: grams, Prior: prior);

    private static RunningTest Pause(DiaryEntry entry, params TestDayState[] states) =>
        new(entry, [.. Grams.Select((g, i) => new TestDay(i + 1, g, i < states.Length ? states[i] : TestDayState.Skipped))], TestStep.Pause, states.Length, DateTimeOffset.UnixEpoch, new DateOnly(2026, 11, 5));

    [Fact]
    public void TestEntryWithoutGroup_IsValid() =>
        Assert.True(Entry().IsValid);

    [Fact]
    public void Testable_RefusesAnAvoidedAllergen_AllowsDosableTraits()
    {
        var settings = Histamine with { Avoid = FoodTraits.Milk | FoodTraits.Fructose };

        Assert.False(Reintroduction.Testable(settings, FoodTraits.Milk));
        Assert.True(Reintroduction.Testable(settings, FoodTraits.Fructose));
        Assert.True(Reintroduction.Testable(settings, FoodTraits.Egg));
        Assert.True(Reintroduction.Testable(settings, FoodTraits.None));
    }

    [Theory]
    [InlineData(KnowledgeGap.Unknown, false)]
    [InlineData(KnowledgeGap.Allergens, false)]
    [InlineData(KnowledgeGap.Histamine, true)]
    [InlineData(KnowledgeGap.None, true)]
    public void Testable_UncheckedAllergens_BlockWhoAvoidsOne(KnowledgeGap gap, bool testable)
    {
        Assert.Equal(testable, Reintroduction.Testable(Histamine with { Avoid = FoodTraits.Milk }, FoodTraits.None, gap));
        Assert.Equal(!testable, Reintroduction.AllergensUnchecked(Histamine with { Avoid = FoodTraits.Milk }, gap));
        Assert.True(Reintroduction.Testable(Histamine, FoodTraits.None, gap));
        Assert.True(Reintroduction.Testable(Histamine with { Avoid = FoodTraits.Fructose }, FoodTraits.None, gap));
    }

    [Theory]
    [InlineData(FoodTraits.Mannitol)]
    [InlineData(FoodTraits.Gos)]
    [InlineData(FoodTraits.Fructans)]
    public void Testable_AllowsEveryAvoidedFodmapTrait(FoodTraits trait)
    {
        var settings = Histamine with { Avoid = trait | FoodTraits.Milk };

        Assert.True(Reintroduction.Testable(settings, trait));
        Assert.False(Reintroduction.Testable(settings, trait | FoodTraits.Milk));
    }

    [Theory]
    [InlineData("tomatenmark")]
    [InlineData("kirschtomate")]
    public void BroaderRefusedWord_OffersNeitherToleratedNorUpTo(string food)
    {
        var settings = Histamine with { NotTolerated = ["tomate"] };

        Assert.Equal("tomate", ReintroductionFoodResult.StillRefusedBy(settings, food));
        Assert.Equal(
            [new TestChoice(TestOutcome.Retest)],
            ReintroductionResult.Choices(Pause(Entry(food), TestDayState.NoComplaints, TestDayState.NoComplaints, TestDayState.NoComplaints), settings));
        Assert.Equal(
            [new TestChoice(TestOutcome.NotTolerated), new TestChoice(TestOutcome.Retest)],
            ReintroductionResult.Choices(Pause(Entry(food), TestDayState.NoComplaints, TestDayState.Stopped), settings));
    }

    [Theory]
    [InlineData(TestOutcome.Tolerated, null)]
    [InlineData(TestOutcome.UpTo, 20)]
    public void BroaderRefusedWord_IsNeverDropped(TestOutcome outcome, int? grams)
    {
        var settings = Histamine with { NotTolerated = ["tomate"] };

        var after = ReintroductionResult.Apply(settings, Entry("tomatenmark"), new TestChoice(outcome, grams));

        Assert.Same(settings, after);
    }

    [Fact]
    public void ExactRefusedWord_IsNoBroaderWord()
    {
        var settings = Histamine with { NotTolerated = ["Tomate"] };

        Assert.Null(ReintroductionFoodResult.StillRefusedBy(settings, "tomate"));
        Assert.Equal("Tomate", ReintroductionFoodResult.StillRefusedBy(settings with { NotTolerated = ["Tomatenmark", "Tomate"] }, "tomatenmark"));
    }

    [Fact]
    public void FoodOnDoesNotTolerate_StillOffersUpTo()
    {
        var settings = Histamine with { NotTolerated = ["Parmesan"] };

        var choices = ReintroductionResult.Choices(Pause(Entry(), TestDayState.NoComplaints, TestDayState.Stopped), settings);

        Assert.Equal([new TestChoice(TestOutcome.UpTo, 10), new TestChoice(TestOutcome.NotTolerated), new TestChoice(TestOutcome.Retest)], choices);
    }

    [Fact]
    public void Tolerated_MovesTheWordFromDoesNotTolerate_WithoutAmount()
    {
        var settings = Histamine with { NotTolerated = ["Parmesan", "Tomate"], Tolerated = ["Parmesan"], ToleratedUpTo = new Dictionary<string, int> { ["Parmesan"] = 5 } };

        var after = ReintroductionResult.Apply(settings, Entry(), new TestChoice(TestOutcome.Tolerated));

        Assert.Equal(["Tomate"], after.NotTolerated);
        Assert.Equal(["Parmesan"], after.Tolerated);
        Assert.Null(after.ToleratedUpTo);
        Assert.True(after.Tolerates("Parmesan", 500));
    }

    [Fact]
    public void UpTo_StoresTheAmount()
    {
        var after = ReintroductionResult.Apply(Histamine with { NotTolerated = ["Parmesan"] }, Entry(), new TestChoice(TestOutcome.UpTo, 20));

        Assert.Null(after.NotTolerated);
        Assert.True(after.Tolerates("Parmesan", 20));
        Assert.False(after.Tolerates("Parmesan", 21));
    }

    [Fact]
    public void NotTolerated_PutsTheWordOnDoesNotTolerate_AndOffTolerates()
    {
        var settings = Histamine with { Tolerated = ["Parmesan"], ToleratedUpTo = new Dictionary<string, int> { ["Parmesan"] = 5 } };

        var after = ReintroductionResult.Apply(settings, Entry(), new TestChoice(TestOutcome.NotTolerated));

        Assert.Equal(["Parmesan"], after.NotTolerated);
        Assert.Null(after.Tolerated);
        Assert.Null(after.ToleratedUpTo);
    }

    [Theory]
    [InlineData(TestOutcome.Retest)]
    [InlineData(TestOutcome.SmallAmounts)]
    public void NoListResult_ChangesNothing(TestOutcome outcome) =>
        Assert.Same(Histamine, ReintroductionResult.Apply(Histamine, Entry(), new TestChoice(outcome)));

    [Theory]
    [InlineData(TestOutcome.Tolerated, null)]
    [InlineData(TestOutcome.UpTo, 20)]
    [InlineData(TestOutcome.NotTolerated, null)]
    public void Undo_RestoresBothLists(TestOutcome outcome, int? grams)
    {
        var before = Histamine with { NotTolerated = ["Tomate"], Tolerated = ["Parmesan"], ToleratedUpTo = new Dictionary<string, int> { ["Parmesan"] = 5 } };
        var prior = ReintroductionResult.Prior(before, Entry());
        var applied = ReintroductionResult.Apply(before, Entry(), new TestChoice(outcome, grams));

        var undone = ReintroductionResult.Undo(applied, Entry(outcome: outcome, grams: grams, prior: prior));

        Assert.Equal(["Tomate"], undone.NotTolerated);
        Assert.Equal(["Parmesan"], undone.Tolerated);
        Assert.Equal(5, undone.ToleratedUpTo!["Parmesan"]);
    }

    [Fact]
    public void Undo_PutsARefusedWordBack()
    {
        var before = Histamine with { NotTolerated = ["Parmesan"] };
        var prior = ReintroductionResult.Prior(before, Entry());
        Assert.True(prior.Refused);
        var applied = ReintroductionResult.Apply(before, Entry(), new TestChoice(TestOutcome.Tolerated));

        var undone = ReintroductionResult.Undo(applied, Entry(outcome: TestOutcome.Tolerated, prior: prior));

        Assert.Equal(["Parmesan"], undone.NotTolerated);
        Assert.Null(undone.Tolerated);
    }

    [Theory]
    [InlineData(TestOutcome.Tolerated, null)]
    [InlineData(TestOutcome.UpTo, 20)]
    [InlineData(TestOutcome.NotTolerated, null)]
    public void Undo_RestoresOtherSpellings_AsTheyWereListed(TestOutcome outcome, int? grams)
    {
        var before = Histamine with
        {
            NotTolerated = ["Tomate"],
            Tolerated = ["Clementine", "Klementinen"],
            ToleratedUpTo = new Dictionary<string, int> { ["Klementinen"] = 5 },
        };
        var prior = ReintroductionResult.Prior(before, Entry("klementine"));
        var applied = ReintroductionResult.Apply(before, Entry("klementine"), new TestChoice(outcome, grams));
        Assert.Equal(outcome != TestOutcome.NotTolerated, applied.Tolerates("klementine", 20));
        Assert.Equal(outcome == TestOutcome.Tolerated, applied.Tolerates("klementine", 21));

        var undone = ReintroductionResult.Undo(applied, Entry("klementine", outcome, grams, prior));

        Assert.Equal(before.NotTolerated, undone.NotTolerated);
        Assert.Equal(before.Tolerated, undone.Tolerated);
        Assert.Equal(before.ToleratedUpTo, undone.ToleratedUpTo);
    }

    [Theory]
    [InlineData("Clementine")]
    [InlineData("Clementinen")]
    public void RefusedInAnotherSpelling_IsTheSameFood_AndComesBackOnUndo(string listed)
    {
        var before = Histamine with { NotTolerated = [listed] };
        var prior = ReintroductionResult.Prior(before, Entry("klementine"));

        Assert.Null(ReintroductionFoodResult.StillRefusedBy(before, "klementine"));
        var applied = ReintroductionResult.Apply(before, Entry("klementine"), new TestChoice(TestOutcome.UpTo, 20));
        Assert.Null(applied.NotTolerated);
        Assert.True(applied.Tolerates("klementine", 20));

        var undone = ReintroductionResult.Undo(applied, Entry("klementine", TestOutcome.UpTo, 20, prior));
        Assert.Equal([listed], undone.NotTolerated);
        Assert.Null(undone.Tolerated);
    }

    [Fact]
    public void Prior_WithOtherSpellings_SurvivesTheDiaryFile()
    {
        var prior = ReintroductionResult.Prior(Histamine with { Tolerated = ["Clementine"] }, Entry("klementine"));

        var read = System.Text.Json.JsonSerializer.Deserialize<TestPrior>(System.Text.Json.JsonSerializer.Serialize(prior));

        Assert.Equal([new PriorWord("Clementine")], read?.Others);
    }

    [Fact]
    public void Finished_LatestRealResultPerFood_SinceTheLastAvoidanceStart_NotInTheFodmapList()
    {
        var day = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        DiaryEntry Result(string id, string food, TestOutcome outcome, int days)
        {
            return Entry(food, outcome) with { Id = id, At = day.AddDays(days), ResultAt = day.AddDays(days + 4) };
        }

        DiaryEntry[] entries =
        [
            Result("old", "Tomate", TestOutcome.Tolerated, -10),
            new("p", "kim", day, DiaryKind.Phase, Phase: DietPhase.Avoidance),
            Result("a", "Parmesan", TestOutcome.NotTolerated, 1),
            Result("b", "parmesan", TestOutcome.UpTo, 8) with { ResultGrams = 10 },
            Result("c", "Spinat", TestOutcome.Retest, 2),
            Result("d", "Avocado", TestOutcome.Tolerated, 3),
        ];

        var finished = ReintroductionFoodResult.Finished(entries);

        Assert.Equal(["parmesan", "Avocado"], finished.Select(f => f.Food));
        Assert.Equal(10, finished[0].Grams);
        Assert.Empty(ReintroductionResult.Finished(entries));
    }

    [Fact]
    public void Finished_ANewerResultReplacesTheOtherSpelling()
    {
        var day = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        DiaryEntry[] entries =
        [
            Entry("Clementine", TestOutcome.Tolerated) with { Id = "a", At = day, ResultAt = day.AddDays(4) },
            Entry("klementine", TestOutcome.NotTolerated) with { Id = "b", At = day.AddDays(8), ResultAt = day.AddDays(12) },
        ];

        var finished = Assert.Single(ReintroductionFoodResult.Finished(entries));
        Assert.Equal(("klementine", TestOutcome.NotTolerated), (finished.Food, finished.Outcome));
    }
}
