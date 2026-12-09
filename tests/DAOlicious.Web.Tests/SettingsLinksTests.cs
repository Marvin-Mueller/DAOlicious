using System.Net;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Help left the settings page for a page of its own (/hilfe), access moved to each person:
/// no page may still point at the old anchors, which would land on the overview.
/// </summary>
public sealed class SettingsLinksTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-links-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public SettingsLinksTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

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
    [InlineData("/")]
    [InlineData("/profile")]
    [InlineData("/profile/person/neu")]
    [InlineData("/hilfe")]
    [InlineData("/neuigkeiten")]
    [InlineData("/entwicklung")]
    [InlineData("/anleitung/teilen")]
    [InlineData("/einkauf")]
    public async Task NoPageLinksToTheOldHelpOrAccessAnchors(string path)
    {
        var html = await _client.GetStringAsync(new Uri(path, UriKind.Relative));

        Assert.DoesNotContain("/profile#hilfe", html, StringComparison.Ordinal);
        Assert.DoesNotContain("/profile#zugang", html, StringComparison.Ordinal);
        Assert.DoesNotContain("%2Fprofile%23", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelpPages_BackLinkToHelp()
    {
        foreach (var path in new[] { "/neuigkeiten", "/entwicklung", "/anleitung/teilen?von=hilfe" })
        {
            var html = await _client.GetStringAsync(new Uri(path, UriKind.Relative));
            Assert.Contains("href=\"/hilfe\" class=\"back-link\"", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task OldAccessAddress_ForwardsToTheSettings()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.GetAsync(new Uri("/profile/zugang", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/profile", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Settings_SitBehindTheTopButton_EatingOutIsATab()
    {
        var html = await _client.GetStringAsync(new Uri("/", UriKind.Relative));
        var tabbar = html[html.IndexOf("class=\"tabbar\"", StringComparison.Ordinal)..];
        tabbar = tabbar[..tabbar.IndexOf("</nav>", StringComparison.Ordinal)];

        Assert.Contains("href=\"/profile\" class=\"topbar__me\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/profile\"", tabbar, StringComparison.Ordinal);
        Assert.Contains("href=\"/auswaerts/speisekarte\"", tabbar, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EatingOut_IsATabRoot_WithoutBackLink()
    {
        foreach (var path in new[] { "/auswaerts", "/auswaerts/speisekarte", RestaurantEndpoints.PagePath })
        {
            var html = await _client.GetStringAsync(new Uri(path, UriKind.Relative));
            Assert.DoesNotContain("class=\"back-link\"", html, StringComparison.Ordinal);
        }
    }
}
