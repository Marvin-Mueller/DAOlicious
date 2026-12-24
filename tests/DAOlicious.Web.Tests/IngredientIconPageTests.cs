using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Drawn ingredient icons (docs/features/ingredient-icons.md): beside the stamped lines in the cooking mode, decorative only.</summary>
public sealed class IngredientIconPageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-icons-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public IngredientIconPageTests()
    {
        var query = new FakeRecipeQuery();
        query.Setup("gratin", TestData.MakeDetail("gratin", Verdict.Green) with
        {
            Ingredients =
            [
                new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining", Icon: "potato"),
                new("1 Prise Muskat", "muskatnuss", null, null, "Supporting"),
            ],
        });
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

    [Fact]
    public async Task StampedLine_ShowsItsIcon_HiddenFromScreenReaders()
    {
        var html = await _client.GetStringAsync(new Uri("/recipe/gratin/cook", UriKind.Relative));

        // Between the amount and the name; the text still reads "800 g Kartoffeln" with one space.
        Assert.Matches(
            "<span class=\"amount-line__qty\">800 g</span> <svg class=\"amount-line__icon\" aria-hidden=\"true\" focusable=\"false\"><use href=\"[^\"#]*ingredients[^\"#]*\\.svg#potato\"",
            html);
        // The line without a stamp has none; its name still takes the last column (CSS).
        Assert.Equal(1, html.Split("class=\"amount-line__icon\"").Length - 1);
    }

    [Fact]
    public async Task RecipePage_StaysAmountAndName()
    {
        var html = await _client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));

        Assert.DoesNotContain("amount-line__icon", html, StringComparison.Ordinal);
    }
}
