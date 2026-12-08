using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Timers on the lock screen: the guide to the Clock app and its way back (docs/features/cooking-mode.md, point 5).</summary>
public sealed class TimerGuideTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-timer-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;

    public TimerGuideTests()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Green, []) with
        {
            Instructions = ["Die Zwiebeln 5 Minuten andünsten."],
        });
        _factory = new ProfileTestFactory(_query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("/recipe/abc/kochen", "/recipe/abc/kochen")]
    [InlineData("/recipe/abc/kochen?original=1", "/recipe/abc/kochen?original=1")]
    [InlineData("https://example.org/recipe/x/kochen", null)]
    [InlineData("//example.org/recipe/x/kochen", null)]
    [InlineData("/recipe//example.org/kochen", null)]
    [InlineData("/recipe/abc", null)]
    [InlineData("/profile", null)]
    [InlineData(null, null)]
    public void Back_only_leads_to_a_cooking_page(string? back, string? expected) =>
        Assert.Equal(expected, TimerGuide.SafeBack(back));

    [Fact]
    public void Address_carries_the_way_back() =>
        Assert.Equal("/anleitung/timer?zurueck=%2Frecipe%2Fabc%2Fkochen", TimerGuide.Address("/recipe/abc/kochen"));

    [Fact]
    public async Task Iphone_guide_names_the_shortcut_and_offers_the_switch()
    {
        using var client = _factory.CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(
            new Uri("/anleitung/timer?geraet=iphone&zurueck=%2Frecipe%2Fabc%2Fkochen", UriKind.Relative)));

        Assert.Contains($"„{TimerGuide.ShortcutName}“", html, StringComparison.Ordinal);
        Assert.Contains("data-clock-switch", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/abc/kochen\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Android_guide_says_it_is_not_possible()
    {
        using var client = _factory.CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri("/anleitung/timer?geraet=android", UriKind.Relative)));

        Assert.DoesNotContain("data-clock-switch", html, StringComparison.Ordinal);
        Assert.Contains("Uhr-App nicht starten", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/hilfe\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cooking_page_links_to_the_guide_and_back()
    {
        using var client = _factory.CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}/kochen", UriKind.Relative)));

        Assert.Contains("data-cook-clock", html, StringComparison.Ordinal);
        Assert.Contains("data-timer-hero", html, StringComparison.Ordinal);
        Assert.Contains(TimerGuide.Address($"/recipe/{TestData.ValidId}/kochen"), html, StringComparison.Ordinal);
    }
}
