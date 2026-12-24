using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>The Nutri-Score letter in the recipe's meta row: only where one is stored, a link only when the page has the nutrition label.</summary>
public sealed class RecipeFactChipTests : IDisposable
{
    private static readonly RecipeScores Scores = new(new('D', PlateParts.None, false), new('C', PlateParts.None, false), []);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-facts-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public RecipeFactChipTests()
    {
        var plain = TestData.MakeDetail("plain", Verdict.Green) with { Flags = [], Ingredients = [new("400 g Reis", "reis", 400, "g", "Defining")], Servings = 2 };
        var values = new StoredNutrition(1m, [new StoredNutritionLine(0, 400m, new Nutrients(800m, 20m, 4m, 120m, 8m, 10m, 30m, 1.2m))], [], []);
        var query = new FakeRecipeQuery();
        query.Setup("plain", plain);
        query.Setup("scored", plain with { Id = "scored", Scores = Scores });
        query.Setup("labelled", plain with { Id = "labelled", Scores = Scores, Nutrition = values });
        _factory = new ProfileTestFactory(query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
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

    private async Task<string> Page(string id) =>
        ShownPage.Of(WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}", UriKind.Relative))));

    [Fact]
    public async Task NoStoredScore_NoChip() =>
        Assert.DoesNotContain("nutri-chip", await Page("plain"), StringComparison.Ordinal);

    [Fact]
    public async Task StoredScore_ShowsThePartysLetter()
    {
        var html = await Page("scored");

        Assert.Contains("<p class=\"recipe__meta nutri-chip\"><span class=\"nutri-chip__letter\" aria-hidden=\"true\">C</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithTheNutritionLabel_TheChipLeadsToIt()
    {
        var html = await Page("labelled");

        Assert.Matches("<a class=\"recipe__meta nutri-chip\" href=\"[^\"]*/recipe/labelled#nutrition-heading\"", html);
        Assert.Contains("id=\"nutrition-heading\"", html, StringComparison.Ordinal);
    }
}
