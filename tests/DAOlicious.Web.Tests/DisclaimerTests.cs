using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>"No medical promise" lives only under "So bewerten wir", linked once from the traffic light.</summary>
public sealed class DisclaimerTests : IDisposable
{
    private const string Note = "Kein medizinisches Versprechen";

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

    [Theory]
    [InlineData("/")]
    [InlineData("/recipe/" + TestData.ValidId)]
    public async Task ListAndRecipePage_CarryNoNoteCard(string url)
    {
        var html = await _client.GetStringAsync(new Uri(url, UriKind.Relative));

        // The recipe page keeps the note only in its print footer.
        Assert.DoesNotContain("disclaimer-hint", html, StringComparison.Ordinal);
        Assert.DoesNotContain("/hinweis/verstanden", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_HasHowWeRate_OnlyOnce()
    {
        var html = await _client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        const string Link = "href=\"/knowledge/rating?";
        var first = html.IndexOf(Link, StringComparison.Ordinal);
        Assert.True(first >= 0);
        Assert.Equal(-1, html.IndexOf(Link, first + 1, StringComparison.Ordinal));
    }

    [Fact]
    public async Task HowWeRate_CarriesTheNote()
    {
        var html = System.Net.WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/knowledge/rating", UriKind.Relative)));

        Assert.Contains(Note, html, StringComparison.Ordinal);
    }
}
