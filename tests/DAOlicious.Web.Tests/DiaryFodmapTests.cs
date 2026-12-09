using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Low FODMAP phases in the diary (wish 8b): start ticks the groups, results change the settings.</summary>
public sealed partial class DiaryEndpointTests
{
    private ProfileStore Profiles => _factory.Services.GetRequiredService<ProfileStore>();

    [Fact]
    public async Task Fodmap_StartTestAndResult_GoIntoTheSettings()
    {
        var page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Low FODMAP beginnen", page, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/phase", ("personId", ProfileStore.DefaultId), ("phase", "Avoidance"), ("diet", "LowFodmap"));
        Assert.True(Fodmap.IsLowFodmap(Profiles.Find(ProfileStore.DefaultId)!.Settings));
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("Low FODMAP: Karenzphase", page, StringComparison.Ordinal);
        Assert.Contains("Empfohlen sind 2 bis 6 Wochen.", page, StringComparison.Ordinal);
        Assert.Contains("data-fodmap-watch", page, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Milchprodukte zählen weiter.", page, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/phase", ("personId", ProfileStore.DefaultId), ("phase", "Testing"), ("diet", "LowFodmap"));
        page = await _client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("name=\"testGroup\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"test\"", page, StringComparison.Ordinal);
        Assert.Contains("data-fodmap-groups", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-fodmap-watch", page, StringComparison.Ordinal);

        _ = await PostAsync("/tagebuch/mahlzeit", ("personId", ProfileStore.DefaultId), ("what", "Glas Milch"), ("testGroup", "Lactose"));
        Assert.Contains(Diary.For(ProfileStore.DefaultId), e => e is { Kind: DiaryKind.Meal, IsTest: true, TestGroup: FodmapGroup.Lactose });

        var resp = await PostAsync("/tagebuch/fodmap-ergebnis", ("personId", ProfileStore.DefaultId), ("group", "Lactose"), ("tolerated", "true"));
        Assert.EndsWith("eingetragen=ergebnis", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var settings = Profiles.Find(ProfileStore.DefaultId)!.Settings;
        Assert.False(settings.LactoseActive);
        Assert.True(settings.Avoid.HasFlag(FoodTraits.Fructans));

        var report = await _client.GetStringAsync(new Uri($"/tagebuch/bericht?person={ProfileStore.DefaultId}", UriKind.Relative));
        Assert.Contains("Low FODMAP: Testphase, seit", report, StringComparison.Ordinal);
        Assert.Contains("FODMAP-Gruppen: Laktose", report, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Gluten")]
    [InlineData("None")]
    [InlineData("")]
    public async Task Fodmap_UnknownGroup_ChangesNothing(string group)
    {
        var before = Profiles.Find(ProfileStore.DefaultId)?.Settings;

        var resp = await PostAsync("/tagebuch/fodmap-ergebnis", ("personId", ProfileStore.DefaultId), ("group", group), ("tolerated", "true"));

        Assert.EndsWith("eingetragen=fehlt", resp.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(before, Profiles.Find(ProfileStore.DefaultId)?.Settings);
    }

    [Fact]
    public async Task Fodmap_TestGroupOnComplaints_IsDropped()
    {
        _ = await PostAsync("/tagebuch/beschwerden", ("personId", ProfileStore.DefaultId), ("complaint", "Bloating"), ("strength", "2"), ("testGroup", "Lactose"));

        Assert.Equal(FodmapGroup.None, Assert.Single(Diary.For(ProfileStore.DefaultId)).TestGroup);
    }
}
