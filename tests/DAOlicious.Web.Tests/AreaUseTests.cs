using System.Net;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>What nobody uses sinks on the start page and is offered for hiding, quietly and once.</summary>
public sealed class AreaUseTests : IDisposable
{
    private static readonly DateOnly Start = new(2026, 1, 5);

    private readonly TestDataDir _dir = new("dao-area-use-");
    private readonly ProfileTestFactory _shared;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public AreaUseTests()
    {
        _shared = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        // What the areas hold counts as use, and the shared data folder holds what other tests enter.
        _factory = _shared.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            _ = services.RemoveAll<DiaryStore>().AddSingleton(new DiaryStore(Path.Combine(_dir, DiaryStore.FileName)));
            _ = services.RemoveAll<MealPlanStore>().AddSingleton(new MealPlanStore(new HouseholdFolder(_dir)));
            _ = services.RemoveAll<ShoppingListStore>().AddSingleton(new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName)));
        }));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private static AreaUses Fresh => new(Start, []);

    private static DateOnly Now => ProfileTestFactory.HouseholdToday;

    private FeatureAreaStore Areas => new(new HouseholdFolder(_dir)) { Today = () => Now };

    private AreaUseStore Use => new(new HouseholdFolder(_dir));

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _shared.Dispose();
        _dir.Dispose();
    }

    private static FeatureArea? Suggested(AreaUses uses, int day, FeatureAreaChoice? choice = null, params FeatureArea[] holding) =>
        uses.Suggest(choice ?? FeatureAreaChoice.AllOn, Start.AddDays(day), holding.Contains);

    [Fact]
    public void Suggest_WaitsTwoMonths_AndNamesOneAreaAtATime()
    {
        Assert.Null(Suggested(Fresh, AreaUses.UnusedDays - 1));
        Assert.Equal(FeatureArea.Diary, Suggested(Fresh, AreaUses.UnusedDays));
        Assert.Equal(FeatureArea.WeekPlan, Suggested(Fresh.Keep(FeatureArea.Diary), 400));
        Assert.Equal(FeatureArea.WeekPlan, Suggested(Fresh, 400, null, FeatureArea.Diary));
    }

    [Fact]
    public void Suggest_CountsFromTheLastUse()
    {
        var uses = Fresh.Used(FeatureArea.Diary, Start.AddDays(50)).Keep(FeatureArea.WeekPlan).Keep(FeatureArea.Shopping);

        Assert.Null(Suggested(uses, 50 + AreaUses.UnusedDays - 1));
        Assert.Equal(FeatureArea.Diary, Suggested(uses, 50 + AreaUses.UnusedDays));
    }

    [Fact]
    public void Suggest_LeavesOutWhatIsHidden_AndGivesALaterAreaItsOwnTime()
    {
        var withoutDiary = FeatureAreaChoice.With(FeatureAreaChoice.All.Where(a => a != FeatureArea.Diary));
        Assert.Equal(FeatureArea.WeekPlan, Suggested(Fresh, 90, withoutDiary));

        SettlingIn settling = new(Start, [new(nameof(SettlingPart.Diary), Start.AddDays(40), ByItself: true)]);
        var joinedLate = FeatureAreaChoice.AllOn with { Settling = settling };
        var uses = Fresh.With(settling);
        // The week has not joined at all, the diary only 50 days ago.
        Assert.Equal(FeatureArea.Shopping, Suggested(uses, 90, joinedLate));
        Assert.Equal(FeatureArea.Diary, Suggested(uses, 100, joinedLate));
        // "Show everything" ends settling in, and the diary keeps its own time.
        Assert.Equal(FeatureArea.WeekPlan, Suggested(uses, 90));
    }

    [Fact]
    public void Suggest_RestsForTheDayOfAnAnswer()
    {
        var uses = Fresh.Keep(FeatureArea.Diary).Answer(Start.AddDays(90));

        Assert.Null(Suggested(uses, 90));
        Assert.Equal(FeatureArea.WeekPlan, Suggested(uses, 91));
    }

    [Fact]
    public void TimeAway_IsNoSignThatAnAreaIsNotNeeded()
    {
        var uses = Fresh.Used(FeatureArea.Diary, Start.AddDays(10)).There(Start.AddDays(10));

        var back = uses.AsOf(Start.AddDays(80));

        Assert.Null(Suggested(back, 80));
        Assert.False(back.Sinks(FeatureArea.Diary, Start.AddDays(80)));
        // The days before the break still count.
        Assert.Equal(FeatureArea.WeekPlan, Suggested(back, 80 + AreaUses.UnusedDays - 11));
        // Without the app for a few days nothing moves.
        Assert.Same(uses, uses.AsOf(Start.AddDays(10 + AreaUses.AwayDays)));
    }

    [Fact]
    public void Suggest_NeverNamesTheAllergyCardsArea_CostsOrNutrition() =>
        Assert.Null(Suggested(AreaUses.MayHide.Aggregate(Fresh, (uses, area) => uses.Keep(area)), 900));

    [Fact]
    public void Sinks_AfterFourWeeks_AndStaysForTheDaySomebodyComesBack()
    {
        var day = Start.AddDays(AreaUses.SinkDays);
        Assert.False(Fresh.Sinks(FeatureArea.Diary, day.AddDays(-1)));
        Assert.True(Fresh.Sinks(FeatureArea.Diary, day));

        var back = Fresh.Used(FeatureArea.Diary, day);
        Assert.True(back.Sinks(FeatureArea.Diary, day));
        Assert.False(back.Sinks(FeatureArea.Diary, day.AddDays(1)));
    }

    [Fact]
    public void Used_OnTheSameDay_ChangesNothing()
    {
        var uses = Fresh.Used(FeatureArea.Diary, Start);
        Assert.Same(uses, uses.Used(FeatureArea.Diary, Start));
    }

    [Theory]
    [InlineData("/diary", FeatureArea.Diary)]
    [InlineData("/diary/cooked", FeatureArea.Diary)]
    [InlineData("/week/plan", FeatureArea.WeekPlan)]
    [InlineData("/today/vote/cast", FeatureArea.WeekPlan)]
    [InlineData("/shopping/recipes", FeatureArea.Shopping)]
    [InlineData("/eating-out/restaurants", FeatureArea.EatingOut)]
    [InlineData("/api/app/v1/week-plan/sync", FeatureArea.WeekPlan)]
    [InlineData("/api/app/v1/recipes", null)]
    [InlineData("/weekly", null)]
    [InlineData("/", null)]
    public void AreaOf_KnowsPagesActionsAndTheApp(string path, FeatureArea? area) => Assert.Equal(area, AreaUseNotes.AreaOf(path));

    [Fact]
    public async Task WhatAScriptLooksUp_IsNotNoted()
    {
        foreach (var path in new[] { "/shopping/places", "/shopping" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("Accept", "*/*");
            using var resp = await _client.SendAsync(request);
            _ = resp.EnsureSuccessStatusCode();
        }

        Assert.False(File.Exists(Path.Combine(_dir, AreaUseStore.FileName)));
    }

    [Fact]
    public async Task APageForPeopleWithoutAnAccount_IsNotNoted()
    {
        Assert.NotEmpty(await Get("/privacy"));

        Assert.False(File.Exists(Path.Combine(_dir, AreaUseStore.FileName)));
    }

    [Fact]
    public async Task OpeningAPage_IsNoted_ButNotWhenStoredAhead()
    {
        using (var ahead = new HttpRequestMessage(HttpMethod.Get, "/diary"))
        {
            ahead.Headers.Add("Accept", "text/html");
            ahead.Headers.Add("Purpose", "prefetch");
            using var stored = await _client.SendAsync(ahead);
            _ = stored.EnsureSuccessStatusCode();
        }

        Assert.False(File.Exists(Path.Combine(_dir, AreaUseStore.FileName)));

        _ = await Get("/diary");

        var use = Assert.Single(Use.Get(Now).Areas);
        Assert.Equal((nameof(FeatureArea.Diary), Now), (use.Area, use.Last));
    }

    [Fact]
    public async Task Hide_TakesTheAreaAway_AndUndoBringsItBackForGood()
    {
        StartedLongAgo(FeatureArea.WeekPlan, FeatureArea.Shopping);
        Assert.Contains("value=\"Diary\"", await Get("/"), StringComparison.Ordinal);

        Assert.Equal("/?hidden=Diary", await Answer(FeatureAreaEndpoints.Hide));

        var html = await Get("/?hidden=Diary");
        Assert.DoesNotContain("nav-diary", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/profile/areas\"", html, StringComparison.Ordinal);

        Assert.Equal("/", await Answer(FeatureAreaEndpoints.Undo));

        html = await Get("/");
        Assert.Contains("nav-diary", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"unused-area\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Keep_NeverAsksAgain()
    {
        StartedLongAgo(FeatureArea.WeekPlan, FeatureArea.Shopping);

        Assert.Equal("/", await Answer(FeatureAreaEndpoints.Keep));

        var html = await Get("/");
        Assert.Contains("nav-diary", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"unused-area\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneQuestionADay_AndAnAnswerToAnotherOne_ChangesNothing()
    {
        StartedLongAgo(FeatureArea.Shopping);
        // From a page stored on another phone: nobody asked about the week yet.
        Assert.Equal("/", await Answer(FeatureAreaEndpoints.Hide, FeatureArea.WeekPlan));
        Assert.True(Areas.Shows(FeatureArea.WeekPlan));

        _ = await Answer(FeatureAreaEndpoints.Keep);

        Assert.DoesNotContain("data-testid=\"unused-area\"", await Get("/"), StringComparison.Ordinal);
        Assert.Equal("/", await Answer(FeatureAreaEndpoints.Hide));
        Assert.True(Areas.Shows(FeatureArea.Diary));
    }

    [Theory]
    [InlineData(FeatureArea.Nutrition)]
    [InlineData(FeatureArea.EatingOut)]
    public async Task Answer_SwitchesNothingElse(FeatureArea area)
    {
        Assert.Equal("/", await Answer(FeatureAreaEndpoints.Hide, area));
        Assert.True(Areas.Shows(area));
    }

    [Fact]
    public void SwitchedOnAgain_InTheSettings_IsKept()
    {
        StartedLongAgo(FeatureArea.WeekPlan, FeatureArea.Shopping);
        Areas.Switch(FeatureArea.Diary, on: false);

        Areas.Save(FeatureAreaChoice.With(FeatureAreaChoice.All));

        Assert.Null(Use.Get(Now).Suggest(Areas.Get(), Now, _ => false));
    }

    /// <summary>Nothing but these areas was used for months.</summary>
    private void StartedLongAgo(params FeatureArea[] kept)
    {
        // Opened every ten days, so it was never away.
        for (var ago = 90; ago > 0; ago -= 10)
        {
            Use.Note(null, null, Now.AddDays(-ago));
        }

        foreach (var area in kept)
        {
            Use.Keep(area, Now);
        }
    }

    private async Task<string?> Answer(string answer, FeatureArea area = FeatureArea.Diary)
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        using var resp = await client.PostFormAsync(
            "/", FeatureAreaEndpoints.UnusedPath, [new(FeatureAreaEndpoints.Field, area.ToString()), new(FeatureAreaEndpoints.AnswerField, answer)]);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        return resp.Headers.Location?.OriginalString;
    }

    private async Task<string> Get(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Accept", "text/html");
        using var resp = await _client.SendAsync(request);
        return await resp.Content.ReadAsStringAsync();
    }
}
