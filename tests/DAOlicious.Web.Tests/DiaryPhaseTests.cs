using System.Net;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Elimination diet phases on the diary page (ADR 0025, stage 4).</summary>
public sealed partial class DiaryEndpointTests
{
    [Fact]
    public async Task Phase_StartTestAndEnd_GuideTheDiary()
    {
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("data-tour=\"diary-phase\"", page, StringComparison.Ordinal);
        Assert.Contains("Karenzphase beginnen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"test\"", page, StringComparison.Ordinal);

        var resp = await PostAsync("/tagebuch/phase", ("personId", ProfileStore.DefaultId), ("phase", "Avoidance"));
        Assert.EndsWith("eingetragen=phase", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Tag 1", page, StringComparison.Ordinal);
        Assert.Contains("Weiter zur Testphase", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-fodmap-watch", page, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/phase", ("personId", ProfileStore.DefaultId), ("phase", "Testing"));
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("name=\"test\"", page, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/mahlzeit", ("personId", ProfileStore.DefaultId), ("what", "Tomate"), ("test", "true"));
        Assert.Contains(Diary.For(ProfileStore.DefaultId), e => e is { Kind: DiaryKind.Meal, IsTest: true, Title: "Tomate" });
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("1-mal getestet, 0-mal Beschwerden danach", page, StringComparison.Ordinal);
        var report = await _client.GetStringAsync(new Uri($"/tagebuch/bericht?person={ProfileStore.DefaultId}", UriKind.Relative));
        Assert.Contains("Testphase, seit", report, StringComparison.Ordinal);
        Assert.Contains("Test: Tomate", report, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/phase", ("personId", ProfileStore.DefaultId), ("phase", "None"));
        Assert.Null(DiaryPhases.Current(Diary.For(ProfileStore.DefaultId)));
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Auslassdiät beendet", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Diagnosis")]
    [InlineData("7")]
    [InlineData("")]
    public async Task Phase_Unknown_StoresNothing(string phase)
    {
        var resp = await PostAsync("/tagebuch/phase", ("personId", ProfileStore.DefaultId), ("phase", phase));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task TestFlag_OutsideMeals_IsDropped()
    {
        _ = await PostAsync("/tagebuch/beschwerden", ("personId", ProfileStore.DefaultId), ("complaint", "Headache"), ("strength", "2"), ("test", "true"));

        Assert.False(Assert.Single(Diary.For(ProfileStore.DefaultId)).IsTest);
    }
}
