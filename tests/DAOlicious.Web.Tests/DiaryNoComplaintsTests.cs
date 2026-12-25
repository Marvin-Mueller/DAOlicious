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

        Assert.Contains("action=\"/diary/no-symptoms\"", page, StringComparison.Ordinal);
        Assert.Contains($"name=\"day\" value=\"{Day(1)}\"", page, StringComparison.Ordinal);
        // The tap shows the state at once (js/instant.js); an earlier action's toast stays gone in the re-render.
        Assert.Matches("action=\"/diary/no-symptoms\"[^>]*data-instant=\"done\"[^>]*data-instant-refresh=\"added\"", page);
        Assert.Matches("<span class=\"tried__state tried__state--ok\" hidden data-instant-done", page);
        Assert.Contains("1 Mahlzeit zählt noch nicht", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoComplaints_Post_StoresOneEntryPerDay_AndTheDayCounts()
    {
        MealYesterday();

        var first = await PostAsync("/diary/no-symptoms", ("personId", ProfileStore.DefaultId), ("day", Day(1)));
        var again = await PostAsync("/diary/no-symptoms", ("personId", ProfileStore.DefaultId), ("day", Day(1)));

        Assert.EndsWith("added=ohne-beschwerden", first.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.EndsWith("added=ohne-beschwerden", again.Headers.Location?.OriginalString, StringComparison.Ordinal);
        _ = Assert.Single(Diary.For(ProfileStore.DefaultId), e => e.Kind == DiaryKind.NoComplaints);
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PageHref(ProfileStore.DefaultId, "ohne-beschwerden"), UriKind.Relative));
        Assert.Contains("Tag ohne Beschwerden eingetragen.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("action=\"/diary/no-symptoms\" data-enhance data-instant=\"done\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Mahlzeit zählt noch nicht", page, StringComparison.Ordinal);
        Assert.Contains(">1 von 10<", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("morgen")]
    [InlineData("2026-13-40")]
    [InlineData("")]
    public async Task NoComplaints_RefusesBrokenAndFutureDays(string day)
    {
        var value = day == "morgen" ? Day(-1) : day;

        var resp = await PostAsync("/diary/no-symptoms", ("personId", ProfileStore.DefaultId), ("day", value));

        Assert.EndsWith("added=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.DoesNotContain(Diary.For(ProfileStore.DefaultId), e => e.Kind == DiaryKind.NoComplaints);
    }

    [Fact]
    public async Task NoComplaints_DayWithComplaints_OffersNoButton()
    {
        MealYesterday();
        _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, DateTimeOffset.UtcNow.AddDays(-1), DiaryKind.Complaint, Complaints: Complaints.Nose, Strength: 1), DateTimeOffset.UtcNow);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));

        Assert.DoesNotContain("action=\"/diary/no-symptoms\" data-enhance data-instant=\"done\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoComplaints_TodayWithComplaints_TodayCardKeepsGoodDisabled_AndPostIsRefused()
    {
        _ = Diary.Add(new DiaryEntry("", ProfileStore.DefaultId, DateTimeOffset.UtcNow, DiaryKind.Complaint, Complaints: Complaints.Nose, Strength: 1), DateTimeOffset.UtcNow);

        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Matches("<button data-day-bound type=\"submit\" class=\"segmented__item\" aria-pressed=\"false\" disabled", page);

        var resp = await PostAsync("/diary/no-symptoms", ("personId", ProfileStore.DefaultId), ("day", Day(0)));
        Assert.DoesNotContain("ohne-beschwerden", resp.Headers.Location?.OriginalString ?? "", StringComparison.Ordinal);
        Assert.DoesNotContain(Diary.For(ProfileStore.DefaultId), e => e.Kind == DiaryKind.NoComplaints);
    }

    [Fact]
    public async Task FromTheStartPage_BothAnswersLeadBackToIt()
    {
        var good = await PostAsync("/diary/no-symptoms", ("personId", ProfileStore.DefaultId), ("day", Day(0)), (DiaryEndpoints.FromField, DiaryEndpoints.FromStart));
        var bad = await PostAsync("/diary/symptoms", ("personId", ProfileStore.DefaultId), ("complaint", "Nose"), (DiaryEndpoints.FromField, DiaryEndpoints.FromStart));

        Assert.Equal("/?added=ohne-beschwerden", good.Headers.Location?.OriginalString);
        Assert.StartsWith("/?added=", bad.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }
}
