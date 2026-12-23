using System.Net;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>The privacy notice renders every section and is reachable from Help and tours.</summary>
public sealed class PrivacyPageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-privacy-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public PrivacyPageTests()
    {
        _ = Directory.CreateDirectory(_dir);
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

    [Fact]
    public async Task Page_NamesWhatIsStored_AndWhereDataGoes()
    {
        var html = await _client.GetStringAsync(new Uri("/privacy", UriKind.Relative));

        Assert.Contains("<h1 class=\"page-title\">Datenschutz</h1>", html, StringComparison.Ordinal);
        foreach (var id in new[] { "privacy-stored", "privacy-browser", "privacy-out", "privacy-delete", "privacy-legal" })
        {
            Assert.Contains($"id=\"{id}\"", html, StringComparison.Ordinal);
        }

        Assert.Contains("Claude (Anthropic)", html, StringComparison.Ordinal);
        Assert.Contains("OpenStreetMap", html, StringComparison.Ordinal);
        Assert.Contains("Overpass", html, StringComparison.Ordinal);
        Assert.Contains("Gesundheitsdaten</strong>", html, StringComparison.Ordinal);
        Assert.Contains("EDÖB", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/help\" class=\"back-link\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostedInstance_ShowsThePageBeforeSigningIn_AndLinksItFromSignIn()
    {
        _ = new ProfileStore(Path.Combine(_dir, "profiles.json")).Save(null, "Robin", DAOlicious.Domain.IntoleranceSettings.Default);
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var page = new HttpRequestMessage(HttpMethod.Get, "/privacy");
        page.Headers.Accept.ParseAdd("text/html");
        using var response = await client.SendAsync(page);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"privacy-out\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/sign-in\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"avatar", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<a href=\"/help\" class=\"back-link\"", html, StringComparison.Ordinal);

        var signIn = await client.GetStringAsync(new Uri("/sign-in", UriKind.Relative));
        Assert.Contains("href=\"/privacy\"", signIn, StringComparison.Ordinal);
        var invitation = await client.GetStringAsync(new Uri("/invite/unbekannt", UriKind.Relative));
        Assert.Contains("href=\"/privacy\"", invitation, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelpSection_LinksToThePrivacyPage()
    {
        var html = await _client.GetStringAsync(new Uri("/help", UriKind.Relative));

        Assert.Contains("href=\"/privacy\"", html, StringComparison.Ordinal);
    }

    private sealed class HostedFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
