using DAOlicious.Domain;

namespace DAOlicious.Web.Tests;

/// <summary>The result of a guided test (docs/plans/reintroduction.md, stage 2): choose, write into the settings, undo.</summary>
public sealed partial class DiaryEndpointTests
{
    /// <summary>A milk test that went well on day 1 and stopped with medium complaints on day 2: now in its pause.</summary>
    private async Task<string> StoppedOnDayTwoAsync()
    {
        await FodmapTestingAsync();
        var now = DateTimeOffset.UtcNow;
        var day1 = now.AddDays(-2);
        var day2 = now.AddDays(-1);
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1.AddMinutes(-1), DiaryKind.Test, Title: "Milch", TestGroup: FodmapGroup.Lactose, DayGrams: [125, 250, 375]), now));
        var id = TestId;
        DiaryEntry Meal(DateTimeOffset at, int grams)
        {
            return new("", Person, at, DiaryKind.Meal, Title: "Milch", Foods: [new DiaryFood("Milch", Grams: grams)], IsTest: true, TestGroup: FodmapGroup.Lactose, TestId: id);
        }
        Assert.True(Diary.Add(Meal(day1, 125), now));
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1.AddMinutes(1), DiaryKind.NoComplaints), now));
        Assert.True(Diary.Add(Meal(day2, 250), now));
        Assert.True(Diary.Add(new DiaryEntry("", Person, day2.AddHours(1), DiaryKind.Complaint, Complaints: Complaints.Bloating, Strength: 2), now));
        return id;
    }

    [Fact]
    public async Task Result_UpTo_WritesTheAmount_AndUndoTakesItBack()
    {
        var id = await StoppedOnDayTwoAsync();
        var page = await PageAsync();
        Assert.Contains("Was nimmst du mit?", page, StringComparison.Ordinal);
        Assert.Contains("Bis 125 g Milch", page, StringComparison.Ordinal);
        Assert.Contains("data-outcome=\"NotTolerated\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-outcome=\"Tolerated\"", page, StringComparison.Ordinal);

        var chosen = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", id), ("outcome", "UpTo"), ("grams", "125"));

        Assert.EndsWith("eingetragen=test-ergebnis", chosen.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var settings = Profiles.Find(Person)!.Settings;
        Assert.True(settings.Tolerates("Milch", 100));
        Assert.False(settings.Tolerates("Milch", 200));
        Assert.True(settings.LactoseActive);
        var test = Assert.Single(Diary.Tests(Person));
        Assert.Equal((TestOutcome.UpTo, 125), (test.Outcome, test.ResultGrams));
        page = await PageAsync();
        Assert.Contains("Rezepte mit Milch bis 125 g pro Portion", page, StringComparison.Ordinal);
        Assert.Contains("Milch · bis 125 g", page, StringComparison.Ordinal);

        var undone = await PostAsync("/tagebuch/test/rueckgaengig", ("personId", Person), ("testId", id));

        Assert.EndsWith("eingetragen=phase", undone.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.False(Profiles.Find(Person)!.Settings.Tolerates("Milch", 100));
        Assert.Equal(TestOutcome.None, Assert.Single(Diary.Tests(Person)).Outcome);
        Assert.Contains("Was nimmst du mit?", await PageAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Tolerated", "")]
    [InlineData("UpTo", "250")]
    [InlineData("UpTo", "")]
    [InlineData("None", "")]
    [InlineData("Bogus", "")]
    public async Task Result_RefusesAChoiceThatDoesNotFitTheTest(string outcome, string grams)
    {
        var id = await StoppedOnDayTwoAsync();
        var before = Profiles.Find(Person)!.Settings;

        var resp = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", id), ("outcome", outcome), ("grams", grams));

        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(before, Profiles.Find(Person)!.Settings);
        Assert.Equal(TestOutcome.None, Assert.Single(Diary.Tests(Person)).Outcome);
    }

    [Fact]
    public async Task Result_NotBeforeThePause()
    {
        await FodmapTestingAsync();
        _ = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Lactose:Milch"), ("start", "heute"));

        var early = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", TestId), ("outcome", "Retest"));

        Assert.EndsWith("eingetragen=fehlt", early.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(TestOutcome.None, Assert.Single(Diary.Tests(Person)).Outcome);
    }

    [Fact]
    public async Task Result_OnlyOnce_UntilUndone()
    {
        var id = await StoppedOnDayTwoAsync();
        _ = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", id), ("outcome", "NotTolerated"));

        var twice = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", id), ("outcome", "Retest"));

        Assert.EndsWith("eingetragen=fehlt", twice.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(TestOutcome.NotTolerated, Assert.Single(Diary.Tests(Person)).Outcome);
    }

    [Fact]
    public async Task Result_UndoRestoresAnAmountThePersonHadBefore()
    {
        var id = await StoppedOnDayTwoAsync();
        var person = Profiles.Find(Person)!;
        _ = Profiles.Save(person.Id, person.Name, ToleratedAmounts.Add(person.Settings, "Milch", 200), person.Dislikes);

        _ = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", id), ("outcome", "UpTo"), ("grams", "125"));
        Assert.False(Profiles.Find(Person)!.Settings.Tolerates("Milch", 200));
        _ = await PostAsync("/tagebuch/test/rueckgaengig", ("personId", Person), ("testId", id));

        var settings = Profiles.Find(Person)!.Settings;
        Assert.True(settings.Tolerates("Milch", 200));
        Assert.False(settings.Tolerates("Milch", 250));
    }

    [Fact]
    public async Task Result_NoUpToForAFoodThePersonDoesNotTolerate()
    {
        var id = await StoppedOnDayTwoAsync();
        var person = Profiles.Find(Person)!;
        _ = Profiles.Save(person.Id, person.Name, person.Settings with { NotTolerated = ["Milch"] }, person.Dislikes);

        var page = await PageAsync();
        Assert.DoesNotContain("data-outcome=\"UpTo\"", page, StringComparison.Ordinal);
        var resp = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", id), ("outcome", "UpTo"), ("grams", "125"));

        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(TestOutcome.None, Assert.Single(Diary.Tests(Person)).Outcome);
    }

    [Fact]
    public async Task Store_StoresAResultOnlyOnce()
    {
        var id = await StoppedOnDayTwoAsync();
        var now = DateTimeOffset.UtcNow;
        var prior = new TestPrior(Avoided: true);

        Assert.NotNull(Diary.SetTestResult(id, Person, new TestChoice(TestOutcome.NotTolerated), prior, now));
        Assert.Null(Diary.SetTestResult(id, Person, new TestChoice(TestOutcome.Retest), prior, now));
        Assert.Null(Diary.ClearTestResult(id, Person, now, TestOutcome.Retest));
        var before = Diary.ClearTestResult(id, Person, now);

        Assert.Equal(TestOutcome.NotTolerated, before?.Outcome);
        Assert.True(Diary.PutBackTestResult(before!, now));
        Assert.Equal(TestOutcome.NotTolerated, Assert.Single(Diary.Tests(Person)).Outcome);
    }
}
