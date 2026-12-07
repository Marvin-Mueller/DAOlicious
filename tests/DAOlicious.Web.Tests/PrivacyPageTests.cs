using DAOlicious.Web.Profiles;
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
        var html = await _client.GetStringAsync(new Uri("/datenschutz", UriKind.Relative));

        Assert.Contains("<h1 class=\"page-title\">Datenschutz</h1>", html, StringComparison.Ordinal);
        foreach (var id in new[] { "privacy-stored", "privacy-browser", "privacy-out", "privacy-delete" })
        {
            Assert.Contains($"id=\"{id}\"", html, StringComparison.Ordinal);
        }

        Assert.Contains("Claude (Anthropic)", html, StringComparison.Ordinal);
        Assert.Contains("OpenStreetMap", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelpSection_LinksToThePrivacyPage()
    {
        var html = await _client.GetStringAsync(new Uri("/profile", UriKind.Relative));

        Assert.Contains("href=\"/datenschutz\"", html, StringComparison.Ordinal);
    }
}
