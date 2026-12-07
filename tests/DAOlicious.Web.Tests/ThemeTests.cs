using System.Net;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Theme choice (Auto / Hell / Dunkel): parsing, cookie endpoint, html attribute.</summary>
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
        var resp = await _client.GetAsync(new Uri("/darstellung?modus=dunkel&returnUrl=%2Fprofile", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/profile", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{ThemePreference.CookieName}=dunkel", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choose_Auto_DeletesCookie()
    {
        var resp = await _client.GetAsync(new Uri("/darstellung?modus=auto", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("%2F%2Fevil.example")]
    [InlineData("%2F%09evil")] // control character: used to throw in LocalRedirect (500)
    public async Task Choose_RejectsForeignReturnUrl(string returnUrl)
    {
        var resp = await _client.GetAsync(new Uri($"/darstellung?modus=hell&returnUrl={returnUrl}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        Assert.Equal("/", resp.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(null, "<html lang=\"de\">")]
    [InlineData("dunkel", "<html lang=\"de\" data-theme=\"dark\">")]
    [InlineData("hell", "<html lang=\"de\" data-theme=\"light\">")]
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
}
