using System.Text.Json;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>
/// <see cref="WebRecipeId"/> must give the same IDs as the Python ingest
/// (<c>scrape_web.recipe_id_for_url</c>); both suites read one shared fixture.
/// </summary>
public sealed class WebRecipeIdTests
{
    public static TheoryData<string, string, string> FixtureCases()
    {
        var path = Path.Combine(RepoRoot(), "ingest", "tests", "fixtures", "web_recipe_ids.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var data = new TheoryData<string, string, string>();
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            data.Add(c.GetProperty("url").GetString()!, c.GetProperty("canonical").GetString()!, c.GetProperty("id").GetString()!);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FixtureCases))]
    public void MatchesTheIngest(string url, string canonical, string id)
    {
        Assert.Equal(canonical, WebRecipeId.CanonicalAddress(url));
        Assert.Equal(id, WebRecipeId.RecipeIdFor(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://example.com/r")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https:example.com")]
    [InlineData("https:///nohost")]
    [InlineData("example.com/rezept")]
    public void NoIdForAnythingButAWebLink(string? url) =>
        Assert.Null(WebRecipeId.RecipeIdFor(url));

    [Theory]
    [InlineData("http://www.chefkoch.de/rezepte/123/x.html")]
    [InlineData("https://chefkoch.de/rezepte/123/x.html")]
    [InlineData("https://m.chefkoch.de/rezepte/123/x.html")]
    [InlineData("HTTPS://WWW.CHEFKOCH.DE/rezepte/123/x.html")]
    public void ChefkochLinksInAnyFormKeepTheChefkochId(string url) =>
        Assert.Equal("chefkoch-123", WebRecipeId.RecipeIdFor(WebRecipeId.NormalizeChefkoch(url)));

    [Theory]
    [InlineData("https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html", "chefkoch-4432551781096876")]
    [InlineData("https://www.chefkoch.de/rezepte/0/any-slug", "chefkoch-0")]
    [InlineData("https://www.chefkoch.de/rezepte/123/?foo=bar", "chefkoch-123")]
    [InlineData("https://www.chefkoch.de/rezepte/123/#kommentare", "chefkoch-123")]
    [InlineData("  https://www.chefkoch.de/rezepte/123/x.html  ", "chefkoch-123")]
    public void ChefkochRecipeLinks_GiveTheChefkochId(string url, string id) =>
        Assert.Equal(id, WebRecipeId.RecipeIdFor(url));

    /// <summary>
    /// The rule is anchored to the Chefkoch recipe path with ASCII digits: anything else is a
    /// plain web page (web- ID), never a chefkoch- ID that could collide with a real recipe.
    /// </summary>
    [Theory]
    [InlineData("https://evil.example/rezepte/123/x.html")]
    [InlineData("https://evil.example/?u=https://www.chefkoch.de/rezepte/123/")]
    [InlineData("https://www.chefkoch.de/rezepte/")]
    [InlineData("https://www.chefkoch.de/rezepte/123")]
    [InlineData("https://www.chefkoch.de/rezepte/abc/foo.html")]
    [InlineData("https://www.chefkoch.de/rezepte/٤٤٣/foo")]
    [InlineData("https://www.chefkoch.de/magazin/artikel/123/")]
    public void OtherPaths_NeverGetAChefkochId(string url) =>
        Assert.StartsWith("web-", WebRecipeId.RecipeIdFor(url), StringComparison.Ordinal);

    [Theory]
    [InlineData("https://fooby.ch/de/rezepte/21359/risotto")]
    [InlineData("https://notchefkoch.de/rezepte/123/x.html")]
    [InlineData("not a link")]
    public void OtherLinksAreNotNormalised(string url) =>
        Assert.Equal(url, WebRecipeId.NormalizeChefkoch(url));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "ingest")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
