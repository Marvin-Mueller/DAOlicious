using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Cooking course path page and its help group (docs/features/course-paths.md, wish 39b).</summary>
public sealed class CoursePathPageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-paths-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public CoursePathPageTests()
    {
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
    public async Task PathPage_ShowsSteps_Articles_MatchingRecipes_AndNoRecipeNotice()
    {
        _query.Items.Add(new("haupt", "Ofengemüse", "", Verdict.Green, false, [], Tags: ["hauptgericht"]));

        var html = await Get("/knowledge/course/histamine-basics");

        Assert.Contains("<h1 class=\"page-title\">Histaminarm kochen: die Grundlagen</h1>", html, StringComparison.Ordinal);
        Assert.Contains("data-path-step=\"5\"", html, StringComparison.Ordinal);
        Assert.Contains("/knowledge/dao?returnUrl=", html, StringComparison.Ordinal);
        Assert.Contains("Ofengemüse", html, StringComparison.Ordinal);
        Assert.Contains("Noch kein passendes Rezept", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/help#kochkurse\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownPath_ShowsNotFound()
    {
        var html = await Get("/knowledge/course/gibt-es-nicht");

        Assert.DoesNotContain("data-course-path", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/help#kochkurse\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Help_ListsTheCookingCourses()
    {
        var html = await Get("/help");

        Assert.Contains("id=\"kochkurse\"", html, StringComparison.Ordinal);
        Assert.Contains("/knowledge/course/histamine-basics?returnUrl=%2Fhilfe%23kochkurse", html, StringComparison.Ordinal);
        Assert.Contains("5 Schritte", html, StringComparison.Ordinal);
    }

    private Task<string> Get(string url) => _client.GetStringAsync(new Uri(url, UriKind.Relative));
}
