using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>The Nutri-Score letter in the recipe's meta row: only where one is stored, a link only when the page has the nutrition label.</summary>
public sealed class RecipeFactChipTests : IDisposable
{
    private static readonly RecipeScores Scores = new(new('D', PlateParts.None, false), new('C', PlateParts.None, false), []);

    private readonly TestDataDir _dir = new("dao-facts-");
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
        var tooFew = new StoredNutrition(0m, [], [0], []);
        query.Setup("uncounted", plain with { Id = "uncounted", Nutrition = tooFew });
        query.Setup("no-servings", plain with { Id = "no-servings", Nutrition = values, Servings = null });
        query.Setup("nothing-known", plain with { Id = "nothing-known", Nutrition = tooFew, Servings = null });
        _factory = new ProfileTestFactory(query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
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
    public async Task WithTheNutritionLabel_TheChipAndTheEnergyOpenIt()
    {
        var html = await Page("labelled");

        Assert.Contains("<button type=\"button\" class=\"recipe__meta nutri-chip\" popovertarget=\"nutrition-sheet\"", html, StringComparison.Ordinal);
        Assert.Contains("<button type=\"button\" class=\"fact-strip__cell\" popovertarget=\"nutrition-sheet\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"nutrition-sheet\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TooFewLinesCounted_TheSheetNamesThem()
    {
        var html = await Page("uncounted");

        Assert.Contains("id=\"nutrition-sheet\"", html, StringComparison.Ordinal);
        Assert.Contains("zu wenig Angaben", html, StringComparison.Ordinal);
        Assert.Contains("Menge oder Nährwerte fehlen bei: Reis.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutServings_TheSheetSaysSo() =>
        Assert.Contains("Die Anzahl Portionen fehlt.", await Page("no-servings"), StringComparison.Ordinal);

    [Fact]
    public async Task WithoutServings_AndTooFewLinesCounted_BothAreNamedAtOnce() =>
        Assert.Contains("Die Anzahl Portionen fehlt. Menge oder Nährwerte fehlen bei: Reis.", await Page("nothing-known"), StringComparison.Ordinal);

    [Fact]
    public async Task NeverComputed_NoSheet() =>
        Assert.DoesNotContain("id=\"nutrition-sheet\"", await Page("plain"), StringComparison.Ordinal);
}
