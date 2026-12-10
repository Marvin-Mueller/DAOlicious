using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"Without complaints" for a day of the diary: only recorded days count meals as tolerated.</summary>
public sealed partial class DiaryEndpointTests
{
    private string Day(int daysAgo) =>
        _factory.Services.GetRequiredService<AudienceResolver>().Today().AddDays(-daysAgo).ToString(DiaryEndpoints.DayFormat, System.Globalization.CultureInfo.InvariantCulture);

    private void MealYesterday()
    {
        var at = DateTimeOffset.UtcNow.AddDays(-1);
        _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, at, DiaryKind.Meal, Title: "Reis", Foods: [new DiaryFood("Reis")]), DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task NoComplaints_UnknownDay_OffersTheButton_AndTheHintSaysWhyItIsNotCounted()
    {
        MealYesterday();

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("action=\"/tagebuch/ohne-beschwerden\"", page, StringComparison.Ordinal);
        Assert.Contains($"name=\"day\" value=\"{Day(1)}\"", page, StringComparison.Ordinal);
        Assert.Contains("1 Mahlzeit zählt nicht mit", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoComplaints_Post_StoresOneEntryPerDay_AndTheDayCounts()
    {
        MealYesterday();

        var first = await PostAsync("/tagebuch/ohne-beschwerden", ("personId", ProfileStore.DefaultId), ("day", Day(1)));
        var again = await PostAsync("/tagebuch/ohne-beschwerden", ("personId", ProfileStore.DefaultId), ("day", Day(1)));

        Assert.EndsWith("eingetragen=ohne-beschwerden", first.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.EndsWith("eingetragen=ohne-beschwerden", again.Headers.Location?.OriginalString, StringComparison.Ordinal);
        _ = Assert.Single(Diary.For(ProfileStore.DefaultId), e => e.Kind == DiaryKind.NoComplaints);
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PageHref(ProfileStore.DefaultId, "ohne-beschwerden"), UriKind.Relative));
        Assert.Contains("Tag ohne Beschwerden eingetragen.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("action=\"/tagebuch/ohne-beschwerden\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("zählt nicht mit", page, StringComparison.Ordinal);
        Assert.Contains("Bisher: 1 Mahlzeiten, 0 mit Beschwerden.", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("morgen")]
    [InlineData("2026-13-40")]
    [InlineData("")]
    public async Task NoComplaints_RefusesBrokenAndFutureDays(string day)
    {
        var value = day == "morgen" ? Day(-1) : day;

        var resp = await PostAsync("/tagebuch/ohne-beschwerden", ("personId", ProfileStore.DefaultId), ("day", value));

        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.DoesNotContain(Diary.For(ProfileStore.DefaultId), e => e.Kind == DiaryKind.NoComplaints);
    }

    [Fact]
    public async Task NoComplaints_DayWithComplaints_OffersNoButton()
    {
        MealYesterday();
        _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, DateTimeOffset.UtcNow.AddDays(-1), DiaryKind.Complaint, Complaints: Complaints.Nose, Strength: 1), DateTimeOffset.UtcNow);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.DoesNotContain("action=\"/tagebuch/ohne-beschwerden\"", page, StringComparison.Ordinal);
    }
}
