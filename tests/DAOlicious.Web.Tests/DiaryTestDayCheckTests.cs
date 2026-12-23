using DAOlicious.Domain;
using DAOlicious.Web.Diary;

namespace DAOlicious.Web.Tests;

/// <summary>Day marks in a guided test (docs/features/reintroduction.md, stage 4): set with the day check, read by the result.</summary>
public sealed partial class DiaryEndpointTests
{
    [Fact]
    public async Task DayCheck_NoComplaints_KeepsWhatElsePlayedAPart()
    {
        await FodmapTestingAsync();
        _ = await PostAsync("/diary/test/start", ("personId", Person), ("pick", "Lactose:Milch"), ("start", "heute"));
        _ = await PostAsync("/diary/test/eaten", ("personId", Person), ("testId", TestId));
        var page = await PageAsync();
        var card = page[page.IndexOf("data-test-check", StringComparison.Ordinal)..];
        card = card[..card.IndexOf("</form>", StringComparison.Ordinal)];
        // Eaten today: today's marks are the chips on the page, so the check does not repeat (and overwrite) them.
        Assert.DoesNotContain($"name=\"{DiaryDayEndpoints.FactorField}\"", card, StringComparison.Ordinal);
        Assert.DoesNotContain(DiaryDayEndpoints.ShownField, card, StringComparison.Ordinal);

        var check = await PostAsync("/diary/test/no-symptoms", ("personId", Person), ("testId", TestId), (DiaryDayEndpoints.ShownField, "1"), (DiaryDayEndpoints.FactorField, "Alcohol"));

        Assert.EndsWith("added=ohne-beschwerden", check.Headers.Location?.OriginalString, StringComparison.Ordinal);
        _ = Assert.Single(Diary.For(Person), e => e.Kind == DiaryKind.NoComplaints);
        Assert.Equal(DayFactors.Alcohol, Assert.Single(Diary.For(Person), e => e.Kind == DiaryKind.DayMark).Factors);
    }

    [Fact]
    public async Task Result_MarkedTestDay_SuggestsTestingAgainFirst()
    {
        var id = await StoppedOnDayTwoAsync();
        var day2 = Assert.Single(Diary.For(Person), e => e is { Kind: DiaryKind.Meal, TestId: not null } && e.Foods![0].Grams == 250).At;
        Diary.SetDayMark(Person, day2, DayFactors.Painkillers, at => DateOnly.FromDateTime(at.LocalDateTime), DateTimeOffset.UtcNow);

        var page = await PageAsync();

        Assert.Contains("data-test-marked", page, StringComparison.Ordinal);
        Assert.Contains("An Tag 2 spielte noch etwas mit (Schmerzmittel)", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("data-outcome=\"Retest\"", StringComparison.Ordinal) < page.IndexOf("data-outcome=\"UpTo\"", StringComparison.Ordinal));
        var chosen = await PostAsync("/diary/test/result", ("personId", Person), ("testId", id), ("outcome", "UpTo"), ("grams", "125"));
        Assert.EndsWith("added=test-ergebnis", chosen.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }
}
