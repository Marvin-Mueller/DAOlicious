using DAOlicious.Domain;
using DAOlicious.Web.News;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>"No medical promise" once per browser: card on list and recipe page, cookie, order with "What's new".</summary>
public sealed class DisclaimerTests : IDisposable
{
    private const string Card = "class=\"news-hint disclaimer-hint\"";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-disclaimer-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public DisclaimerTests()
    {
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Green, []));
        _factory = new ProfileTestFactory(_query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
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

    [Fact]
    public async Task FirstVisit_ShowsTheNote_BeforeTheTourOffer()
    {
        var html = await Get("/", null);

        Assert.Contains(Card, html, StringComparison.Ordinal);
        Assert.Contains("/hinweis/verstanden?returnUrl=%2F", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tour%3Dstart", html, StringComparison.Ordinal); // one card at a time
    }

    [Fact]
    public async Task RecipePage_ShowsTheNote_UntilConfirmed()
    {
        var url = $"/recipe/{TestData.ValidId}";

        Assert.Contains(Card, await Get(url, null), StringComparison.Ordinal);
        Assert.DoesNotContain(Card, await Get(url, $"{DisclaimerPreference.Cookie}=ok"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirmed_HidesTheNote_AndTheTourOfferFollows()
    {
        var html = await Get("/", $"{DisclaimerPreference.Cookie}=ok; {FirstSetup.Cookie}=spaeter");

        Assert.DoesNotContain(Card, html, StringComparison.Ordinal);
        Assert.Contains("tour%3Dstart", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/?geloescht=abc&q=reis&tour=start", "/hinweis/verstanden?returnUrl=%2F%3Fq%3Dreis\"")]
    [InlineData("/recipe/{0}?einkauf=1&geplant=1&tour=start", "/hinweis/verstanden?returnUrl=%2Frecipe%2F{0}\"")]
    public async Task GotIt_ReturnsWithoutOneOffNotices_OrTheTour(string url, string expected)
    {
        var html = await Get(string.Format(System.Globalization.CultureInfo.InvariantCulture, url, TestData.ValidId), null);

        Assert.Contains(string.Format(System.Globalization.CultureInfo.InvariantCulture, expected, Uri.EscapeDataString(TestData.ValidId)), html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_HasHowWeRate_OnlyOnce()
    {
        var html = await Get($"/recipe/{TestData.ValidId}", null);

        const string Link = "href=\"/profile#bewertung\"";
        var first = html.IndexOf(Link, StringComparison.Ordinal);
        Assert.True(first >= 0);
        Assert.Equal(-1, html.IndexOf(Link, first + 1, StringComparison.Ordinal));
    }

    [Fact]
    public async Task GotIt_SetsTheCookie_AndReturns()
    {
        var resp = await _client.GetAsync(new Uri("/hinweis/verstanden?returnUrl=%2Frecipe%2Fx", UriKind.Relative));

        Assert.Equal("/recipe/x", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{DisclaimerPreference.Cookie}=ok", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GotIt_IgnoresForeignReturnUrls()
    {
        var resp = await _client.GetAsync(new Uri("/hinweis/verstanden?returnUrl=https%3A%2F%2Fevil.example", UriKind.Relative));

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    private async Task<string> Get(string url, string? cookie)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (cookie is not null)
        {
            req.Headers.Add("Cookie", cookie);
        }

        return await (await _client.SendAsync(req)).Content.ReadAsStringAsync();
    }
}
