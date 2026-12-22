using System.Net;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Theme choice (Auto / Hell / Dunkel) and accent color: parsing, cookie endpoint, html attribute.</summary>
public sealed class ThemeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-theme-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public ThemeTests()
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
    [InlineData("hell", ThemeMode.Light)]
    [InlineData("DUNKEL", ThemeMode.Dark)]
    [InlineData("dark", ThemeMode.Dark)]
    [InlineData("auto", ThemeMode.Auto)]
    [InlineData(null, ThemeMode.Auto)]
    [InlineData("<script>", ThemeMode.Auto)]
    public void Parse_KnownValues_UnknownIsAuto(string? value, ThemeMode expected) =>
        Assert.Equal(expected, ThemePreference.Parse(value));

    [Fact]
    public async Task Choose_Dark_SetsCookie_AndRedirectsBack()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?mode=dunkel&returnUrl=%2Fprofile", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/profile", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{ThemePreference.CookieName}=dunkel", cookie, StringComparison.Ordinal);
        Assert.Contains("max-age=34560000", cookie, StringComparison.OrdinalIgnoreCase); // 400 days, like every preference
    }

    [Fact]
    public async Task Choose_Auto_DeletesCookie()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?mode=auto", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("%2F%2Fevil.example")]
    [InlineData("%2F%09evil")] // control character: used to throw in LocalRedirect (500)
    public async Task Choose_RejectsForeignReturnUrl(string returnUrl)
    {
        var resp = await _client.GetAsync(new Uri($"/appearance?mode=hell&returnUrl={returnUrl}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(null, "<html lang=\"de\" data-text-auto=\"\">")]
    [InlineData("dunkel", "<html lang=\"de\" data-theme=\"dark\" data-text-auto=\"\">")]
    [InlineData("hell", "<html lang=\"de\" data-theme=\"light\" data-text-auto=\"\">")]
    public async Task Page_RendersThemeAttribute(string? cookie, string expectedHtmlTag)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/profile");
        if (cookie is not null)
        {
            req.Headers.Add("Cookie", $"{ThemePreference.CookieName}={cookie}");
        }

        var html = await (await _client.SendAsync(req)).Content.ReadAsStringAsync();

        Assert.Contains(expectedHtmlTag, html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pflaume", AccentColor.Plum)]
    [InlineData("HEIDELBEERE", AccentColor.Blueberry)]
    [InlineData("rande", AccentColor.Beetroot)]
    [InlineData("salbei", AccentColor.Sage)]
    [InlineData(null, AccentColor.Blueberry)]
    [InlineData("\"><script>", AccentColor.Blueberry)]
    public void ParseAccent_KnownValues_UnknownIsBlueberry(string? value, AccentColor expected) =>
        Assert.Equal(expected, AccentPreference.Parse(value));

    [Fact]
    public async Task ChooseAccent_SetsCookie_AndKeepsTheme()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?accent=pflaume&returnUrl=%2Fprofile", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/profile", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{AccentPreference.CookieName}=pflaume", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChooseAccent_Default_DeletesCookie()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?accent=heidelbeere", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{AccentPreference.CookieName}=", cookie, StringComparison.Ordinal);
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("pflaume", "data-accent=\"plum\"")]
    [InlineData("rande", "data-accent=\"beetroot\"")]
    [InlineData("salbei", "data-accent=\"sage\"")]
    public async Task Page_RendersAccentAttribute_AndMarksTheChoice(string cookie, string expectedAttribute)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/profile");
        req.Headers.Add("Cookie", $"{AccentPreference.CookieName}={cookie}");

        var html = await (await _client.SendAsync(req)).Content.ReadAsStringAsync();

        Assert.Contains(expectedAttribute, html, StringComparison.Ordinal);
        Assert.Contains($"accent={cookie}&amp;returnUrl=%2Fprofile%3Fsheet%3Ddarstellung\" class=\"accent-picker__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithoutAccentCookie_HasNoAccentAttribute()
    {
        var html = await (await _client.GetAsync(new Uri("/profile", UriKind.Relative))).Content.ReadAsStringAsync();

        Assert.DoesNotContain("data-accent=", html, StringComparison.Ordinal);
    }
}
