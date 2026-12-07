using DAOlicious.Web.News;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The first-visit tour started from the settings (not from the card) used to leave the
/// browser without a "seen" marker, so the news card never came back. The baseline
/// middleware sets the marker once after that tour. Forms posted during a tour return
/// without the tour query, so the tour goes on instead of starting over.
/// </summary>
public sealed class NewsBaselineTests : IDisposable
{
    private const string Confirmed = $"{DisclaimerPreference.Cookie}=ok; {FirstSetup.Cookie}=spaeter";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-news-baseline-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public NewsBaselineTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(null, "start", true)]
    [InlineData(null, "einkauf.start", true)]
    [InlineData("garbage", "start", true)]
    [InlineData(null, null, false)]
    [InlineData(null, "einkauf", false)]
    [InlineData(null, "starter", false)]
    [InlineData("2026.12.07~a.b", "start", false)]
    public void NeedsBaseline_OnlyAfterTheStartTourWithoutMarker(string? seen, string? tours, bool expected)
    {
        Assert.Equal(expected, NewsPreference.NeedsBaseline(seen, tours));
    }

    [Fact]
    public async Task AfterTheStartTour_TheLatestVersionCountsAsSeen()
    {
        var cookies = await SetCookies($"{Confirmed}; {NewsPreference.ToursCookie}=start");

        var seen = Assert.Single(cookies, c => c.StartsWith($"{NewsPreference.SeenCookie}=", StringComparison.Ordinal));
        Assert.StartsWith($"{NewsPreference.SeenCookie}={NewsCatalog.Shared.Latest}~", seen, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Confirmed)]
    [InlineData($"{Confirmed}; {NewsPreference.ToursCookie}=einkauf")]
    public async Task WithoutTheStartTour_NothingIsMarked(string cookie)
    {
        Assert.DoesNotContain(await SetCookies(cookie), c => c.StartsWith($"{NewsPreference.SeenCookie}=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WithAMarker_ItIsLeftAlone()
    {
        var marker = new SeenMarker("2000.01.01", new HashSet<string>(StringComparer.Ordinal)).Serialize();

        var cookies = await SetCookies($"{Confirmed}; {NewsPreference.ToursCookie}=start; {NewsPreference.SeenCookie}={marker}");

        Assert.DoesNotContain(cookies, c => c.StartsWith($"{NewsPreference.SeenCookie}=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/?tour=heute-fuer", "/")]
    [InlineData("/einkauf?tour=einkauf,heute-fuer&neu=1", "/einkauf")]
    [InlineData("/?showRed=true&tour=start&q=reis#top", "/?showRed=true&q=reis#top")]
    [InlineData("/?tourist=1", "/?tourist=1")]
    [InlineData("https://evil.example/?tour=start", "/")]
    public void ReturnUrl_DropsTheTourQuery(string returnUrl, string expected)
    {
        Assert.Equal(expected, ProfileEndpoints.SafeReturnUrl(returnUrl));
    }

    [Fact]
    public async Task SeenLink_KeepsTheTourItLeadsInto()
    {
        var resp = await _client.GetAsync(new Uri("/neuigkeiten/gesehen?returnUrl=%2F%3Ftour%3Dstart", UriKind.Relative));

        Assert.Equal("/?tour=start", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task TodayForChip_ReturnsWithoutRestartingTheTour()
    {
        var resp = await _client.GetAsync(new Uri("/fuer/waehlen?alle=1&returnUrl=%2F%3Ftour%3Dheute-fuer", UriKind.Relative));

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task ClosingTheCardDuringATour_DoesNotStartItOver()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/?tour=heute-fuer&neu=1");
        req.Headers.Add("Cookie", Confirmed);
        using var resp = await _client.SendAsync(req);
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Contains("news-hint__close", html, StringComparison.Ordinal);
        Assert.Contains("/neuigkeiten/gesehen?returnUrl=%2F\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tour%3Dheute-fuer", html, StringComparison.Ordinal);
    }

    private async Task<IReadOnlyList<string>> SetCookies(string cookie)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/");
        req.Headers.Add("Cookie", cookie);
        using var resp = await _client.SendAsync(req);
        return resp.Headers.TryGetValues("Set-Cookie", out var values) ? [.. values] : [];
    }
}
