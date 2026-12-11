using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Guided test in the low FODMAP test phase (docs/plans/reintroduction.md, stage 1): start, eat, day check, end.</summary>
public sealed partial class DiaryEndpointTests
{
    private const string Person = ProfileStore.DefaultId;

    private async Task FodmapTestingAsync()
    {
        _ = await PostAsync("/tagebuch/phase", ("personId", Person), ("phase", "Avoidance"), ("diet", "LowFodmap"));
        _ = await PostAsync("/tagebuch/phase", ("personId", Person), ("phase", "Testing"), ("diet", "LowFodmap"));
    }

    private string TestId => Assert.Single(Diary.Tests(Person)).Id;

    private async Task<string> PageAsync() => await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

    [Fact]
    public async Task Test_StartEatCheck_WalksTheFirstDay()
    {
        await FodmapTestingAsync();
        var page = await PageAsync();
        Assert.Contains("Nächsten Test starten", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Lactose:Milch\"", page, StringComparison.Ordinal);

        var start = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Lactose:Milch"), ("grams1", ""), ("grams2", ""), ("grams3", ""), ("start", "heute"));
        Assert.EndsWith("eingetragen=phase", start.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var test = Assert.Single(Diary.Tests(Person));
        Assert.Equal(("Milch", FodmapGroup.Lactose), (test.Title, test.TestGroup));
        Assert.Equal([125, 250, 375], test.DayGrams);
        Assert.DoesNotContain(Diary.For(Person), e => e.Kind == DiaryKind.Test);
        page = await PageAsync();
        Assert.Contains("Heute: 125 g Milch", page, StringComparison.Ordinal);
        Assert.Contains("action=\"/tagebuch/test/gegessen\"", page, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/test/gegessen", ("personId", Person), ("testId", TestId));
        var meal = Assert.Single(Diary.For(Person), e => e.Kind == DiaryKind.Meal);
        Assert.Equal((true, FodmapGroup.Lactose, TestId), (meal.IsTest, meal.TestGroup, meal.TestId));
        Assert.Equal(125m, Assert.Single(meal.Foods!).Grams);
        page = await PageAsync();
        Assert.Contains("Wie ging&#x27;s nach dem Test?", page, StringComparison.Ordinal);

        var check = await PostAsync("/tagebuch/test/ohne-beschwerden", ("personId", Person), ("testId", TestId));
        Assert.EndsWith("eingetragen=ohne-beschwerden", check.Headers.Location?.OriginalString, StringComparison.Ordinal);
        _ = Assert.Single(Diary.For(Person), e => e.Kind == DiaryKind.NoComplaints);
        page = await PageAsync();
        Assert.Contains("Morgen: 250 g Milch", page, StringComparison.Ordinal);

        // A second "Gegessen" the same day is refused: one test day per day.
        var again = await PostAsync("/tagebuch/test/gegessen", ("personId", Person), ("testId", TestId));
        Assert.EndsWith("eingetragen=fehlt", again.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Test_TypedAmounts_AndTomorrow_AreKept()
    {
        await FodmapTestingAsync();

        _ = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Fructose:Mango"), ("grams1", "50"), ("grams2", ""), ("grams3", "120"), ("start", DiaryTestEndpoints.Tomorrow));

        var test = Assert.Single(Diary.Tests(Person));
        Assert.Equal([50, 100, 120], test.DayGrams);
        Assert.Contains("Startet morgen mit 50 g Mango.", await PageAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Lactose:Milch", "-5")]
    [InlineData("Lactose:Bergkäse", "")]
    [InlineData("Lactose", "")]
    public async Task Test_Start_RefusesUnknownFoodsAndBrokenAmounts(string pick, string grams)
    {
        await FodmapTestingAsync();

        var resp = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", pick), ("grams1", grams), ("start", "heute"));

        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Empty(Diary.Tests(Person));
    }

    [Fact]
    public async Task Test_Start_NeedsTheLowFodmapTestPhase_AndNoRunningTest()
    {
        var outside = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Lactose:Milch"), ("start", "heute"));
        Assert.EndsWith("eingetragen=fehlt", outside.Headers.Location?.OriginalString, StringComparison.Ordinal);

        await FodmapTestingAsync();
        _ = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Lactose:Milch"), ("start", "heute"));
        var second = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Fructose:Mango"), ("start", "heute"));

        Assert.EndsWith("eingetragen=fehlt", second.Headers.Location?.OriginalString, StringComparison.Ordinal);
        _ = Assert.Single(Diary.Tests(Person));
    }

    [Fact]
    public async Task Test_MilkAllergy_IsNeverOffered()
    {
        await FodmapTestingAsync();
        var person = Profiles.Find(Person)!;
        _ = Profiles.Save(person.Id, person.Name, person.Settings with { Avoid = person.Settings.Avoid | FoodTraits.Milk }, person.Dislikes);

        var page = await PageAsync();
        var resp = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Lactose:Milch"), ("start", "heute"));

        Assert.DoesNotContain("value=\"Lactose:Milch\"", page, StringComparison.Ordinal);
        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Test_End_StopsTheTest_AndOffersTheNextOne()
    {
        await FodmapTestingAsync();
        _ = await PostAsync("/tagebuch/test/start", ("personId", Person), ("pick", "Lactose:Milch"), ("start", "heute"));

        _ = await PostAsync("/tagebuch/test/beenden", ("personId", Person), ("testId", TestId));

        _ = Assert.NotNull(Assert.Single(Diary.Tests(Person)).EndedAt);
        Assert.Contains("data-test-start", await PageAsync(), StringComparison.Ordinal);
    }
}
