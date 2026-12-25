using System.Net;
using DAOlicious.Web.Household;
using DAOlicious.Web.News;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Switchable areas (ADR 0078): the rules, the store, the news mapping and what the pages leave out.</summary>
public sealed class FeatureAreaTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-areas-");
    private readonly ProfileStore _people;
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public FeatureAreaTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), _people);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private FeatureAreaStore Store => new(new HouseholdFolder(_dir));

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    [Fact]
    public void AllOn_ShowsEveryArea_AndIsNotAChoiceYet()
    {
        Assert.All(FeatureAreaChoice.All, a => Assert.True(FeatureAreaChoice.AllOn.Shows(a)));
        Assert.False(FeatureAreaChoice.AllOn.Chosen);
    }

    [Fact]
    public void Costs_NeedTheShoppingList()
    {
        var noShopping = FeatureAreaChoice.With([FeatureArea.WeekPlan, FeatureArea.Budget]);

        Assert.False(noShopping.Shows(FeatureArea.Shopping));
        Assert.False(noShopping.Shows(FeatureArea.Budget));
        Assert.True(noShopping.Shows(FeatureArea.WeekPlan));
        Assert.True(noShopping.Chosen);
    }

    [Fact]
    public void FromForm_TurnsOnTheNamedAreas_AndIgnoresUnknownValues()
    {
        var choice = FeatureAreaChoice.FromForm(["Diary", "Shopping", "Rating", "99", null]);

        Assert.Equal([FeatureArea.Shopping, FeatureArea.Diary], choice.Shown);
    }

    [Fact]
    public void Store_WithoutFile_IsAllOn_AndKeepsAChoice()
    {
        Assert.Equal(FeatureAreaChoice.AllOn.Shown, Store.Get().Shown);

        Store.Save(FeatureAreaChoice.With([FeatureArea.Shopping]));

        var stored = Store.Get();
        Assert.True(stored.Chosen);
        Assert.Equal([FeatureArea.Shopping], stored.Shown);
        Assert.True(File.Exists(Path.Combine(_dir, FeatureAreaStore.FileName)));
        Assert.Contains(FeatureAreaStore.FileName, DataFiles.NextToProfiles);
    }

    [Theory]
    [InlineData("/week", null, FeatureArea.WeekPlan)]
    [InlineData("/week", "plan-budget", FeatureArea.Budget)]
    [InlineData("/shopping/pantry", "pantry-items", FeatureArea.Shopping)]
    [InlineData("/shopping", "shop-prices", FeatureArea.Budget)]
    [InlineData("/eating-out/menu", "menu-dishes", FeatureArea.EatingOut)]
    [InlineData("/diary/report", "report-parts", FeatureArea.Diary)]
    [InlineData("/recipe/*", "nutrition", FeatureArea.Nutrition)]
    public void News_BelongsToTheAreaItPointsAt(string path, string? target, FeatureArea area) =>
        Assert.Equal(area, NewsAreas.Of(path, target));

    [Theory]
    [InlineData("/recipe/*", "recipe-why")]
    [InlineData("/profile", null)]
    [InlineData("/", "today-card")]
    [InlineData("/einkaufen", null)]
    public void News_AboutTheCore_HasNoArea(string path, string? target) =>
        Assert.Null(NewsAreas.Of(path, target));

    [Fact]
    public void Tours_OfASwitchedOffArea_AreLeftOut()
    {
        var choice = FeatureAreaChoice.With([FeatureArea.WeekPlan]);

        Assert.False(choice.Shows(Tours.Shopping));
        Assert.True(choice.Shows(Tours.Plan));
        Assert.True(choice.Shows(Tours.Start));
    }

    [Fact]
    public async Task Tabs_LeaveOutSwitchedOffAreas()
    {
        Store.Save(FeatureAreaChoice.With([FeatureArea.WeekPlan, FeatureArea.Shopping]));

        var html = await Get("/");

        Assert.Contains("data-tour=\"nav-plan\"", html, StringComparison.Ordinal);
        Assert.Contains("data-tour=\"nav-shopping\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tour=\"nav-diary\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tour=\"nav-eating-out\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryAreaOff_KeepsTodayAndRecipes()
    {
        Store.Save(FeatureAreaChoice.With([]));

        var html = await Get("/");

        Assert.Contains("data-tour=\"nav-today\"", html, StringComparison.Ordinal);
        Assert.Contains("data-tour=\"nav-recipes\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tour=\"nav-plan\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tour=\"nav-shopping\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SettingsPage_ShowsOneSwitchPerArea_CostsUnderShopping()
    {
        Store.Save(FeatureAreaChoice.With([FeatureArea.Shopping]));

        var html = await Get(FeatureAreaEndpoints.Path);

        Assert.All(FeatureAreaChoice.All, a => Assert.Contains($"id=\"area-{a}\"", html, StringComparison.Ordinal));
        Assert.Matches("id=\"area-Shopping\"[^>]*checked", html);
        Assert.DoesNotMatch("id=\"area-Diary\"[^>]*checked", html);
        Assert.Contains("toggle toggle--sub\" for=\"area-Budget\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_TakesTheSwitchedOnAreas()
    {
        using var resp = await Post(FeatureAreaEndpoints.Path, [new("areas", "1"), new("area", "Diary"), new("area", "Nutrition")]);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal([FeatureArea.Diary, FeatureArea.Nutrition], Store.Get().Shown);
    }

    [Fact]
    public async Task FirstSetup_AsksForNoAreas()
    {
        Assert.DoesNotContain("name=\"area\"", await Get("/"), StringComparison.Ordinal);

        using var resp = await Post("/setup", [new("name", "Kim"), new("returnUrl", "/")]);

        Assert.Equal("Kim", Assert.Single(_people.GetAll()).Name);
        Assert.False(Store.Get().Chosen);
    }

    [Fact]
    public async Task SettlingIn_ShowsTheCore_AndOneTapShowsEverything()
    {
        var settling = new FeatureAreaStore(new HouseholdFolder(_dir)) { IsNew = () => true, Today = () => new(2026, 1, 5) };
        settling.Advance();

        var html = await Get("/");
        Assert.Contains("data-tour=\"nav-shopping\"", html, StringComparison.Ordinal);
        Assert.Contains("data-tour=\"nav-eating-out\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tour=\"nav-plan\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tour=\"nav-diary\"", html, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"show-everything\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tour=\"shop-views\"", await Get("/shopping"), StringComparison.Ordinal);

        using var resp = await Post(FeatureAreaEndpoints.AllPath, [new("returnUrl", "/")]);

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
        html = await Get("/");
        Assert.Contains("data-tour=\"nav-plan\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"show-everything\"", html, StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> Post(string path, KeyValuePair<string, string>[] fields)
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        return await client.PostFormAsync("/", path, fields);
    }

    private async Task<string> Get(string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await _client.SendAsync(req);
        return await resp.Content.ReadAsStringAsync();
    }
}
