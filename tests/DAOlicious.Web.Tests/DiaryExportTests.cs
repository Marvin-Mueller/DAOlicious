using System.Net;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>The nutrition CSV export from the doctor report (wish 12g).</summary>
public sealed partial class DiaryEndpointTests
{
    [Fact]
    public async Task Report_OffersBothDownloads_ForItsPersonAndPeriod_OnceAMealHasValues()
    {
        var empty = await _client.GetStringAsync(new Uri($"/tagebuch/bericht?person={ProfileStore.DefaultId}", UriKind.Relative));
        Assert.DoesNotContain(DiaryExportEndpoints.Path, empty, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/mahlzeit", ("personId", ProfileStore.DefaultId), ("recipeId", "pasta"));
        var report = await _client.GetStringAsync(new Uri($"/tagebuch/bericht?person={ProfileStore.DefaultId}&wochen=12", UriKind.Relative));

        Assert.Contains($"href=\"/tagebuch/naehrwerte.csv?person={ProfileStore.DefaultId}&amp;wochen=12\" download", report, StringComparison.Ordinal);
        Assert.Contains($"href=\"/tagebuch/naehrwerte.csv?person={ProfileStore.DefaultId}&amp;wochen=12&amp;je=tag\" download", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Csv_PerMeal_And_PerDay_CarryTheStoredValues()
    {
        _ = await PostAsync("/tagebuch/mahlzeit", ("personId", ProfileStore.DefaultId), ("recipeId", "pasta"));
        _ = await PostAsync("/tagebuch/mahlzeit", ("personId", ProfileStore.DefaultId), ("what", "Käsebrot, mit Butter"));

        using var meals = await _client.GetAsync(new Uri(DiaryExportEndpoints.Href(ProfileStore.DefaultId, 4, perDay: false), UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, meals.StatusCode);
        Assert.Equal("text/csv", meals.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("naehrwerte-mahlzeiten-", meals.Content.Headers.ContentDisposition?.FileNameStar ?? meals.Content.Headers.ContentDisposition?.FileName, StringComparison.Ordinal);
        Assert.True(meals.Headers.CacheControl?.NoStore);
        var mealText = await meals.Content.ReadAsStringAsync();
        var mealLines = mealText.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Tag,Uhrzeit,Mahlzeit,Energie (kcal),Fett (g)", mealLines[0], StringComparison.Ordinal);
        Assert.Equal(3, mealLines.Length);
        Assert.Contains(mealLines, l => l.Contains(",Pasta mit Zucchini,400,10,2,60,4,5,15,0.6,0", StringComparison.Ordinal));
        Assert.Contains(mealLines, l => l.EndsWith(",\"Käsebrot, mit Butter\",,,,,,,,,", StringComparison.Ordinal));

        var days = (await _client.GetStringAsync(new Uri(DiaryExportEndpoints.Href(ProfileStore.DefaultId, 4, perDay: true), UriKind.Relative)))
            .TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Tag,Mahlzeiten,Mahlzeiten mit Werten,Energie (kcal)", days[0], StringComparison.Ordinal);
        Assert.EndsWith(",2,1,400,10,2,60,4,5,15,0.6", Assert.Single(days[1..]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Csv_ForAnUnknownPerson_IsNotFound()
    {
        using var resp = await _client.GetAsync(new Uri(DiaryExportEndpoints.Href("niemand", 4, perDay: false), UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }
}
