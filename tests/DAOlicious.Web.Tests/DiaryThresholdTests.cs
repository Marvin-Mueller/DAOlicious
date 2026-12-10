using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Threshold offers in the diary hints (docs/features/personal-thresholds.md, wish 16b).</summary>
public sealed partial class DiaryEndpointTests
{
    private void AvoidFructose_WithFiveSmallMeals()
    {
        var profiles = _factory.Services.GetRequiredService<ProfileStore>();
        var person = profiles.Find(ProfileStore.DefaultId)!;
        _ = profiles.Save(person.Id, person.Name, person.Settings with { Avoid = FoodTraits.Fructose }, person.Dislikes);
        var now = DateTimeOffset.UtcNow;
        var small = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small };
        for (var i = 1; i <= ThresholdSuggestions.MinTolerated; i++)
        {
            _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, now.AddDays(-i), DiaryKind.Meal, Title: "Joghurt mit Honig",
                Foods: [new DiaryFood("Honig", Doses: small)]), now);
            _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, now.AddDays(-i), DiaryKind.NoComplaints), now);
        }
    }

    private FoodTraits SmallAmountsFine =>
        _factory.Services.GetRequiredService<ProfileStore>().Find(ProfileStore.DefaultId)!.Settings.SmallAmountsFine;

    [Fact]
    public async Task Offer_Yes_SetsSmallAmountsFine_AndUndoClearsIt()
    {
        AvoidFructose_WithFiveSmallMeals();

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Fruktose in kleinen Mengen", page, StringComparison.Ordinal);
        Assert.Contains("5-mal ohne Beschwerden", page, StringComparison.Ordinal);

        var yes = await PostAsync("/tagebuch/schwelle", ("personId", ProfileStore.DefaultId), ("trait", "Fructose"), ("answer", "ja"));
        Assert.EndsWith("eingetragen=schwelle-Fructose", yes.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(FoodTraits.Fructose, SmallAmountsFine);
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PageHref(ProfileStore.DefaultId, "schwelle-Fructose"), UriKind.Relative));
        Assert.Contains("value=\"zurueck\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"ja\"", page, StringComparison.Ordinal);

        var undo = await PostAsync("/tagebuch/schwelle", ("personId", ProfileStore.DefaultId), ("trait", "Fructose"), ("answer", "zurueck"));
        Assert.EndsWith("eingetragen=schwelle-zurueck", undo.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(FoodTraits.None, SmallAmountsFine);
    }

    [Fact]
    public async Task Offer_NotNow_HidesIt_WithoutATimelineEntry()
    {
        AvoidFructose_WithFiveSmallMeals();

        var later = await PostAsync("/tagebuch/schwelle", ("personId", ProfileStore.DefaultId), ("trait", "Fructose"), ("answer", "spaeter"), ("count", "5"));

        Assert.EndsWith("eingetragen=schwelle-spaeter", later.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.DoesNotContain("Fruktose in kleinen Mengen", page, StringComparison.Ordinal);
        Assert.DoesNotContain(Diary.For(ProfileStore.DefaultId), e => e.Kind == DiaryKind.ThresholdDismissed);
        var dismissal = Assert.Single(Diary.Dismissals(ProfileStore.DefaultId));
        Assert.Equal(("Fructose", 5), (dismissal.Key, dismissal.Tolerated));
        Assert.Equal(FoodTraits.None, SmallAmountsFine);
    }

    [Theory]
    [InlineData("Gluten", "ja")]
    [InlineData("Sorbitol", "ja")]
    [InlineData("Fructose", "vielleicht")]
    public async Task Offer_RefusesTraitsThePersonDoesNotAvoid_AndUnknownAnswers(string trait, string answer)
    {
        AvoidFructose_WithFiveSmallMeals();

        var resp = await PostAsync("/tagebuch/schwelle", ("personId", ProfileStore.DefaultId), ("trait", trait), ("answer", answer));

        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(FoodTraits.None, SmallAmountsFine);
    }

    [Fact]
    public void Doses_SurviveTheDiaryFile()
    {
        AvoidFructose_WithFiveSmallMeals();

        var reloaded = new DiaryStore(Diary.FilePath).For(ProfileStore.DefaultId);

        Assert.All(reloaded.Where(e => e.Kind == DiaryKind.Meal), e => Assert.Equal(DoseClass.Small, e.Foods![0].Doses![FoodTraits.Fructose]));
    }
}
