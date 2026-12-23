using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>How-to hints show once (declutter): a key in the dao-seen cookie leaves the hint out.</summary>
public sealed class OnceHintTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-once-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public OnceHintTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient();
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
    public async Task FirstVisit_ShowsTheHint_WithItsKey()
    {
        var html = await _client.GetStringAsync(new Uri("/profile", UriKind.Relative));

        Assert.Contains("data-once=\"theme-auto\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("check-off.theme-auto", false)]
    [InlineData("check-off", true)]
    public async Task SeenKey_LeavesOnlyThatHintOut(string seen, bool shows)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/profile");
        req.Headers.Add("Cookie", $"{OnceHint.Cookie}={seen}");

        using var resp = await _client.SendAsync(req);
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Equal(shows, html.Contains("data-once=\"theme-auto\"", StringComparison.Ordinal));
    }
}
