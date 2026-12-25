using System.Net;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Help left the settings page for a page of its own (/help), access moved to each person:
/// no page may still point at the old anchors, which would land on the overview.
/// </summary>
public sealed class SettingsLinksTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-links-");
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
        _dir.Dispose();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/profile")]
    [InlineData("/profile/person/new")]
    [InlineData("/help")]
    [InlineData("/news")]
    [InlineData("/roadmap")]
    [InlineData("/guide/share")]
    [InlineData("/shopping")]
    public async Task NoPageLinksToTheOldHelpOrAccessAnchors(string path)
    {
        var html = await _client.GetStringAsync(new Uri(path, UriKind.Relative));

        Assert.DoesNotContain("/profile#hilfe", html, StringComparison.Ordinal);
        Assert.DoesNotContain("/profile#zugang", html, StringComparison.Ordinal);
        Assert.DoesNotContain("%2Fprofile%23", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("%2Fweek", "/week")]
    [InlineData("%2F%2Fevil.example", "/")]
    [InlineData("%2F%09%2Fevil.example", "/")]
    [InlineData("%2F%5Cevil.example", "/")]
    [InlineData("https%3A%2F%2Fevil.example", "/")]
    public async Task HelpPage_BackLink_OnlyToLocalPaths(string from, string expected)
    {
        var html = await _client.GetStringAsync(new Uri($"/help?from={from}", UriKind.Relative));

        Assert.Contains($"href=\"{expected}\" class=\"back-link\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelpPages_BackLinkToHelp()
    {
        foreach (var path in new[] { "/news", "/roadmap", "/guide/share?from=hilfe" })
        {
            var html = await _client.GetStringAsync(new Uri(path, UriKind.Relative));
            Assert.Contains("href=\"/help\" class=\"back-link\"", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task OldAccessAddress_ForwardsToTheSettings()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.GetAsync(new Uri("/profile/access", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/profile", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Settings_SitBehindTheTopButton_EatingOutIsARowOnToday()
    {
        var html = await _client.GetStringAsync(new Uri("/", UriKind.Relative));
        var tabbar = html[html.IndexOf("class=\"tabbar\"", StringComparison.Ordinal)..];
        tabbar = tabbar[..tabbar.IndexOf("</nav>", StringComparison.Ordinal)];

        Assert.Contains("href=\"/profile\" class=\"topbar__me\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/profile\"", tabbar, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/eating-out", tabbar, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/diary\"", tabbar, StringComparison.Ordinal);
        Assert.Contains("href=\"/eating-out\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/diary\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EatingOut_LeadsBackToToday()
    {
        foreach (var path in new[] { "/eating-out", "/eating-out/menu", RestaurantEndpoints.PagePath })
        {
            var html = await _client.GetStringAsync(new Uri(path, UriKind.Relative));
            Assert.Contains("href=\"/\" class=\"back-link\"", html, StringComparison.Ordinal);
        }
    }
}
