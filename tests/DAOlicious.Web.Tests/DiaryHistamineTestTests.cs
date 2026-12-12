using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;

namespace DAOlicious.Web.Tests;

/// <summary>Histamine tests with a typed food (docs/plans/reintroduction.md, stage 3): start, refuse, result on the lists.</summary>
public sealed partial class DiaryEndpointTests
{
    private async Task HistamineTestingAsync()
    {
        _ = await PostAsync("/tagebuch/phase", ("personId", Person), ("phase", "Avoidance"), ("diet", "Histamine"));
        _ = await PostAsync("/tagebuch/phase", ("personId", Person), ("phase", "Testing"), ("diet", "Histamine"));
    }

    [Fact]
    public async Task Histamine_TypedFood_StartsWithItsCanonicalName()
    {
        await HistamineTestingAsync();
        var page = await PageAsync();
        Assert.Contains("Welches Lebensmittel testest du?", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"pick\"", page, StringComparison.Ordinal);

        var start = await PostAsync("/tagebuch/test/start", ("personId", Person), ("food", "tomate"), ("grams1", "20"), ("grams2", ""), ("grams3", ""), ("start", "heute"));

        Assert.EndsWith("eingetragen=phase", start.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var test = Assert.Single(Diary.Tests(Person));
        Assert.Equal(("tomate", FodmapGroup.None), (test.Title, test.TestGroup));
        Assert.Equal([20, 40, 60], test.DayGrams);
        page = await PageAsync();
        Assert.Contains("Test: Histamin", page, StringComparison.Ordinal);
        Assert.Contains("Heute: 20 g Tomate", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Bergkäse", "20", DiaryTestEndpoints.UnknownFood, "Dieses Lebensmittel kennen die Rezepte noch nicht")]
    [InlineData("Altkäse", "20", DiaryTestEndpoints.UnknownFood, "Dieses Lebensmittel kennen die Rezepte noch nicht")]
    [InlineData("Parmesan", "20", DiaryTestEndpoints.AvoidedFood, "Das testest du nicht zu Hause")]
    [InlineData("Tomate", "", "fehlt", "Nichts eingetragen")]
    public async Task Histamine_RefusesUnknownAvoidedOrAmountlessFoods(string food, string grams, string status, string notice)
    {
        await HistamineTestingAsync();
        var person = Profiles.Find(Person)!;
        _ = Profiles.Save(person.Id, person.Name, person.Settings with { Avoid = person.Settings.Avoid | FoodTraits.Milk }, person.Dislikes);

        var resp = await PostAsync("/tagebuch/test/start", ("personId", Person), ("food", food), ("grams1", grams), ("start", "heute"));

        Assert.EndsWith("eingetragen=" + status, resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Empty(Diary.Tests(Person));
        Assert.Contains(notice, await _client.GetStringAsync(new Uri(resp.Headers.Location!.OriginalString, UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Histamine_ResultGoesOnTheLists_AndUndoTakesItBack()
    {
        await HistamineTestingAsync();
        var person = Profiles.Find(Person)!;
        _ = Profiles.Save(person.Id, person.Name, person.Settings with { NotTolerated = ["tomate"] }, person.Dislikes);
        var now = DateTimeOffset.UtcNow;
        var day1 = now.AddDays(-2);
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1.AddMinutes(-1), DiaryKind.Test, Title: "tomate", DayGrams: [20, 40, 60]), now));
        var id = TestId;
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1, DiaryKind.Meal, Title: "Tomate", Foods: [new DiaryFood("Tomate", Grams: 20)], IsTest: true, TestId: id), now));
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1.AddHours(1), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 3), now));
        var page = await PageAsync();
        Assert.Contains("Was nimmst du mit?", page, StringComparison.Ordinal);
        Assert.Contains("das nächste Lebensmittel testen", page, StringComparison.Ordinal);

        var chosen = await PostAsync("/tagebuch/test/ergebnis", ("personId", Person), ("testId", id), ("outcome", "NotTolerated"));

        Assert.EndsWith("eingetragen=test-ergebnis", chosen.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(["tomate"], Profiles.Find(Person)!.Settings.NotTolerated);
        page = await PageAsync();
        Assert.Contains("Tomate steht jetzt unter „Verträgt nicht“", page, StringComparison.Ordinal);
        Assert.Contains("data-finished-foods", page, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/test/rueckgaengig", ("personId", Person), ("testId", id));

        Assert.Equal(["tomate"], Profiles.Find(Person)!.Settings.NotTolerated);
        Assert.Equal(TestOutcome.None, Assert.Single(Diary.Tests(Person)).Outcome);
    }

    [Fact]
    public async Task Histamine_BroaderRefusedWord_IsNamedInTheResult()
    {
        await HistamineTestingAsync();
        var person = Profiles.Find(Person)!;
        _ = Profiles.Save(person.Id, person.Name, person.Settings with { NotTolerated = ["tomate"] }, person.Dislikes);
        var now = DateTimeOffset.UtcNow;
        var day1 = now.AddDays(-2);
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1.AddMinutes(-1), DiaryKind.Test, Title: "tomatenmark", DayGrams: [20, 40, 60]), now));
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1, DiaryKind.Meal, Title: "Tomatenmark", Foods: [new DiaryFood("tomatenmark", Grams: 20)], IsTest: true, TestId: TestId), now));
        Assert.True(Diary.Add(new DiaryEntry("", Person, day1.AddHours(1), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 3), now));

        var page = await PageAsync();

        Assert.Contains("data-still-refused", page, StringComparison.Ordinal);
        Assert.Contains("„Tomate“ unter „Verträgt nicht“ deckt dieses Lebensmittel mit ab", page, StringComparison.Ordinal);
    }

    /// <summary>What the recipes of the test DB know (lower-case canonical names as in production): tomato without traits, parmesan with milk; older flags only for "Altkäse".</summary>
    private sealed class FoodCatalog : IIngredientCatalog
    {
        public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) =>
            query?.Trim().ToUpperInvariant() switch
            {
                "TOMATE" => new IngredientInfo("tomate", "Tomate", null, 1),
                "PARMESAN" => new IngredientInfo("parmesan", "Parmesan", new FlaggedIngredientDto("Parmesan", "Seasoning", "Avoid", [], false, "Low", null, Contains: ["Milk"]), 1),
                "ALTKÄSE" => new IngredientInfo("altkäse", "Altkäse", null, 1, LegacyOnly: true),
                _ => null,
            };
    }
}
