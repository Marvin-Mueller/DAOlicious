using DAOlicious.Web.News;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>
/// A browser without a "seen" marker cannot tell what is new, so the baseline middleware sets
/// the marker on the first visit to the recipe list, and only there. Forms posted during a tour return
/// without the tour query, so the tour goes on instead of starting over.
/// </summary>
public sealed class NewsBaselineTests : IDisposable
{
    private const string Confirmed = $"{FirstSetup.Cookie}=spaeter";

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
    [InlineData(Confirmed)]
    [InlineData($"{Confirmed}; {NewsPreference.ToursCookie}=start")]
    [InlineData($"{Confirmed}; {NewsPreference.SeenCookie}=garbage")]
    public async Task FirstVisitToTheList_TheLatestVersionCountsAsSeen(string cookie)
    {
        var cookies = await SetCookies(cookie);

        var seen = Assert.Single(cookies, c => c.StartsWith($"{NewsPreference.SeenCookie}=", StringComparison.Ordinal));
        Assert.StartsWith($"{NewsPreference.SeenCookie}={NewsCatalog.Shared.Latest}~", seen, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/help")]
    [InlineData("/healthz")]
    [InlineData("/manifest.webmanifest")]
    public async Task OtherPages_MarkNothing(string path)
    {
        Assert.DoesNotContain(await SetCookies(Confirmed, path), c => c.StartsWith($"{NewsPreference.SeenCookie}=", StringComparison.Ordinal));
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
    [InlineData("/shopping?tour=einkauf,heute-fuer&new=1", "/shopping")]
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
        var resp = await _client.GetAsync(new Uri("/news/seen?returnUrl=%2F%3Ftour%3Dstart", UriKind.Relative));

        Assert.Equal("/?tour=start", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task TodayForChip_ReturnsWithoutRestartingTheTour()
    {
        var resp = await _client.GetAsync(new Uri("/for/choose?all=1&returnUrl=%2F%3Ftour%3Dheute-fuer", UriKind.Relative));

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task ClosingTheCardDuringATour_DoesNotStartItOver()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/?tour=heute-fuer&new=1");
        req.Headers.Add("Cookie", $"{Confirmed}; {NewsPreference.SeenCookie}=2026.01.01");
        using var resp = await _client.SendAsync(req);
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Contains("news-hint__close", html, StringComparison.Ordinal);
        Assert.Contains("/news/seen?returnUrl=%2F\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tour%3Dheute-fuer", html, StringComparison.Ordinal);
    }

    private async Task<IReadOnlyList<string>> SetCookies(string cookie, string path = "/")
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, path);
        req.Headers.Add("Cookie", cookie);
        using var resp = await _client.SendAsync(req);
        return resp.Headers.TryGetValues("Set-Cookie", out var values) ? [.. values] : [];
    }
}
