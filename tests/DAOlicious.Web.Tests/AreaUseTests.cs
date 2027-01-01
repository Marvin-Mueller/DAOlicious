using System.Net;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>What nobody uses sinks on the start page and is offered for hiding, quietly and once.</summary>
public sealed class AreaUseTests : IDisposable
{
    private static readonly DateOnly Start = new(2026, 1, 5);

    private readonly TestDataDir _dir = new("dao-area-use-");
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public AreaUseTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private static AreaUses Fresh => new(Start, []);

    private static DateOnly Now => DateOnly.FromDateTime(DateTime.UtcNow);

    private FeatureAreaStore Areas => new(new HouseholdFolder(_dir)) { Today = () => Now };

    private AreaUseStore Use => new(new HouseholdFolder(_dir));

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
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

        var joinedLate = FeatureAreaChoice.AllOn with
        {
            Settling = new(Start, [new(nameof(SettlingPart.Diary), Start.AddDays(40), ByItself: true)]),
        };
        // The week has not joined at all, the diary only 50 days ago.
        Assert.Equal(FeatureArea.Shopping, Suggested(Fresh, 90, joinedLate));
        Assert.Equal(FeatureArea.Diary, Suggested(Fresh, 100, joinedLate));
    }

    [Fact]
    public void Suggest_NeverNamesTheAllergyCardsArea_CostsOrNutrition() =>
        Assert.Null(Suggested(AreaUses.MayHide.Aggregate(Fresh, (uses, area) => uses.Keep(area)), 900));

    [Fact]
    public void Sinks_AfterFourWeeks_AndStaysForTheDaySomebodyComesBack()
    {
        var day = Start.AddDays(AreaUses.SinkDays);
        Assert.False(Fresh.Sinks(FeatureArea.Diary, FeatureAreaChoice.AllOn, day.AddDays(-1)));
        Assert.True(Fresh.Sinks(FeatureArea.Diary, FeatureAreaChoice.AllOn, day));

        var back = Fresh.Used(FeatureArea.Diary, day);
        Assert.True(back.Sinks(FeatureArea.Diary, FeatureAreaChoice.AllOn, day));
        Assert.False(back.Sinks(FeatureArea.Diary, FeatureAreaChoice.AllOn, day.AddDays(1)));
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
    public async Task OpeningAPage_IsNoted_ButNotWhenStoredAhead()
    {
        using (var ahead = new HttpRequestMessage(HttpMethod.Get, "/diary"))
        {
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
        StartedLongAgo();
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
        StartedLongAgo();

        Assert.Equal("/", await Answer(FeatureAreaEndpoints.Keep));

        var html = await Get("/");
        Assert.Contains("nav-diary", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"unused-area\"", html, StringComparison.Ordinal);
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
        StartedLongAgo();
        Areas.Switch(FeatureArea.Diary, on: false);

        Areas.Save(FeatureAreaChoice.With(FeatureAreaChoice.All));

        Assert.Null(Use.Get(Now).Suggest(Areas.Get(), Now, _ => false));
    }

    /// <summary>Everything but the diary was kept, and nothing was used for months.</summary>
    private void StartedLongAgo()
    {
        Use.Note(null, Now.AddDays(-90));
        foreach (var area in AreaUses.MayHide.Where(a => a != FeatureArea.Diary))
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
        using var resp = await _client.GetAsync(new Uri(url, UriKind.Relative));
        return await resp.Content.ReadAsStringAsync();
    }
}
