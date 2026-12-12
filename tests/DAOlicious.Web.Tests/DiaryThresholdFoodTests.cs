using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Ingredient offers in the diary hints (docs/features/personal-thresholds.md, wish 16c).</summary>
public sealed partial class DiaryEndpointTests
{
    private void FiveMealsWithParmesan()
    {
        var now = DateTimeOffset.UtcNow;
        decimal[] grams = [12m, 30m, 17m, 8m, 25m];
        for (var i = 0; i < grams.Length; i++)
        {
            _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, now.AddDays(-i - 1), DiaryKind.Meal, Title: "Risotto",
                Foods: [new DiaryFood("Parmesan", FoodLoads.Histamine, Grams: grams[i])]), now);
            _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, now.AddDays(-i - 1), DiaryKind.NoComplaints), now);
        }
    }

    private IntoleranceSettings DefaultSettings =>
        _factory.Services.GetRequiredService<ProfileStore>().Find(ProfileStore.DefaultId)!.Settings;

    [Fact]
    public async Task FoodOffer_Yes_AddsTheWordWithItsAmount_AndUndoTakesItOff()
    {
        FiveMealsWithParmesan();

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("mit 15 g oder mehr pro Portion. Bis zu welcher Menge pro Portion als okay zählen?", page, StringComparison.Ordinal);
        // The amount is set in the offer itself: the shared stepper, starting at the offer's median.
        Assert.Matches("<input id=\"offer-amount-0\" type=\"number\" name=\"grams\"[^>]*value=\"15\"[^>]*required", page);
        Assert.Contains("aria-label=\"Parmesan: mehr\"", page, StringComparison.Ordinal);
        // The person's own amounts under the stepper, described for screen readers.
        Assert.Contains("<p id=\"offer-logged-0\" class=\"diary-offer__logged\">Deine Mahlzeiten: 8 bis 30 g</p>", page, StringComparison.Ordinal);
        Assert.Matches("<input id=\"offer-amount-0\"[^>]*aria-describedby=\"offer-logged-0\"", page);

        var yes = await PostAsync("/diary/threshold-ingredient", ("personId", ProfileStore.DefaultId), ("food", "parmesan"), ("grams", "15"), ("answer", "ja"));
        Assert.EndsWith("eingetragen=schwelle-zutat-Parmesan", yes.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(["Parmesan"], DefaultSettings.Tolerated);
        Assert.Equal(15, DefaultSettings.UpTo("Parmesan"));
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PageHref(ProfileStore.DefaultId, "schwelle-zutat-Parmesan"), UriKind.Relative));
        Assert.Contains("Parmesan bis 15 g pro Portion zählt jetzt als okay", page, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"ja\"", page, StringComparison.Ordinal);

        var undo = await PostAsync("/diary/threshold-ingredient", ("personId", ProfileStore.DefaultId), ("food", "Parmesan"), ("answer", "zurueck"));
        Assert.EndsWith("eingetragen=schwelle-zurueck", undo.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Null(DefaultSettings.Tolerated);
        Assert.Null(DefaultSettings.ToleratedUpTo);
    }

    [Fact]
    public async Task FoodOffer_Yes_KeepsTheAmountThePersonSet()
    {
        FiveMealsWithParmesan();

        var yes = await PostAsync("/diary/threshold-ingredient", ("personId", ProfileStore.DefaultId), ("food", "Parmesan"), ("grams", "9"), ("answer", "ja"));

        Assert.EndsWith("eingetragen=schwelle-zutat-Parmesan", yes.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(9, DefaultSettings.UpTo("Parmesan"));
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PageHref(ProfileStore.DefaultId, "schwelle-zutat-Parmesan"), UriKind.Relative));
        Assert.Contains("Parmesan bis 9 g pro Portion zählt jetzt als okay", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FoodOffer_NotNow_IsRemembered()
    {
        FiveMealsWithParmesan();

        var later = await PostAsync("/diary/threshold-ingredient", ("personId", ProfileStore.DefaultId), ("food", "Parmesan"), ("answer", "spaeter"), ("count", "5"));

        Assert.EndsWith("eingetragen=schwelle-spaeter", later.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.DoesNotContain("offer-amount-0", page, StringComparison.Ordinal);
        Assert.Equal(("food:Parmesan", 5), Assert.Single(Diary.Dismissals(ProfileStore.DefaultId)) is var d ? (d.Key, d.Tolerated) : default);
    }

    [Theory]
    [InlineData("Unbekannt", "15")]
    [InlineData("Parmesan", "0")]
    [InlineData("Parmesan", "99999")]
    [InlineData("Parmesan", "viel")]
    public async Task FoodOffer_RefusesUnknownFoodsAndAmounts(string food, string grams)
    {
        FiveMealsWithParmesan();

        var resp = await PostAsync("/diary/threshold-ingredient", ("personId", ProfileStore.DefaultId), ("food", food), ("grams", grams), ("answer", "ja"));

        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Null(DefaultSettings.Tolerated);
    }

    [Fact]
    public void Grams_SurviveTheDiaryFile()
    {
        FiveMealsWithParmesan();

        var reloaded = new DiaryStore(Diary.FilePath).For(ProfileStore.DefaultId);

        Assert.Equal([12m, 30m, 17m, 8m, 25m], reloaded.Where(e => e.Kind == DiaryKind.Meal).OrderByDescending(e => e.At).Select(e => e.Foods![0].Grams));
    }
}
