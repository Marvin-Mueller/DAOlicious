using System.Net;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Language choice: cookie endpoint, browser detection, rendered page language.</summary>
public sealed class LanguageEndpointTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-lang-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public LanguageEndpointTests()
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

    [Fact]
    public async Task Choose_SetsCookie_AndRedirectsBack()
    {
        var resp = await _client.GetAsync(new Uri("/language?code=gsw-be&returnUrl=%2Fprofile", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/profile", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{LanguagePreference.CookieName}=gsw-be", cookie, StringComparison.Ordinal);
        Assert.Contains("max-age=34560000", cookie, StringComparison.OrdinalIgnoreCase); // 400 days, like every preference
    }

    [Theory]
    [InlineData("auto")]
    [InlineData("<script>")]
    public async Task Choose_AutoOrUnknown_DeletesCookie(string code)
    {
        var resp = await _client.GetAsync(new Uri($"/language?code={Uri.EscapeDataString(code)}", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null, "es-ES,es;q=0.9", "lang=\"es\"", "Ajustes")]
    [InlineData(null, "de-CH", "lang=\"de-CH\"", "Einstellungen")]
    [InlineData("en", "de-DE", "lang=\"en\"", "Settings")]
    [InlineData("gsw-zh", "en", "lang=\"gsw-CH\"", "Iistellige")]
    public async Task Page_UsesChosenOrBrowserLanguage(string? cookie, string acceptLanguage, string htmlLang, string title)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/profile");
        req.Headers.AcceptLanguage.ParseAdd(acceptLanguage);
        if (cookie is not null)
        {
            req.Headers.Add("Cookie", $"{LanguagePreference.CookieName}={cookie}");
        }

        var html = await (await _client.SendAsync(req)).Content.ReadAsStringAsync();

        Assert.Contains($"<html {htmlLang}", html, StringComparison.Ordinal);
        Assert.Contains($"<h1 class=\"page-title\">{title}</h1>", html, StringComparison.Ordinal);
    }
}
