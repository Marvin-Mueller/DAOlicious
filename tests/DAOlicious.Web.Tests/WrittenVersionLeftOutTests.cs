using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>A written version works the substitutes in; what the party leaves out goes from it like from the derived view.</summary>
public sealed class WrittenVersionLeftOutTests : IDisposable
{
    private const string Id = "salat";

    private readonly TestDataDir _dir = new("dao-written-left-out-");
    private readonly ProfileStore _people;

    public WrittenVersionLeftOutTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    /// <summary>Lists of its own per call, as when read from the DB: flags of two texts are never equal objects.</summary>
    private static FlaggedIngredientDto Mustard() =>
        new("Senf", "garnish", "Avoid", ["Histamine"], false, "None", null, CanonicalName: "senf");

    private static FakeRecipeQuery Salad()
    {
        var swap = new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", "", Remaining: new LoadDto("WellTolerated", false, "None", [], []));
        RecipeIngredientDto celery = new("1 Knollensellerie", "knollensellerie", 1, null, "Defining");
        RecipeIngredientDto mustard = new("1 EL Senf", "senf", 1, "EL", "Garnish");
        var recipe = TestData.MakeDetail(Id, Verdict.Yellow) with
        {
            Ingredients = [celery, mustard, new("200 ml Sahne", "sahne", 200, "ml", "Supporting")],
            Flags =
            [
                Mustard(),
                new("Sahne", "supporting", "WellTolerated", [], false, "High", swap, Alternatives: [swap], CanonicalName: "sahne"),
            ],
            Instructions = ["Sahne und Senf verrühren."],
        };
        var query = new FakeRecipeQuery();
        query.Setup(Id, recipe);
        query.WrittenVariants[Id] =
        [
            new(StoredVariant.OriginalBase, "2=Laktosefreie Sahne", Verdict.Yellow,
                [new(celery, 0), new(mustard, 1), new(new("200 ml Laktosefreie Sahne", "laktosefreie sahne", 200, "ml", "Supporting"), 2)],
                [Mustard()], ["Laktosefreie Sahne und Senf nur lauwarm verrühren."], [], null, null, null, null, false, "hash", "2026-12-08T10:00:00Z"),
        ];
        return query;
    }

    private async Task<string> PageAsync(string address)
    {
        await using var factory = new ProfileTestFactory(Salad(), _people);
        using var client = factory.CreateClient();
        return ShownPage.Of(WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/recipe/{Id}{address}", UriKind.Relative))));
    }

    [Fact]
    public async Task RecipePage_DropsTheLineAndNamesItInTheFold()
    {
        var html = await PageAsync("");

        Assert.Contains("nur lauwarm", html, StringComparison.Ordinal); // the written version is shown
        var start = html.IndexOf("class=\"list ingredients\"", StringComparison.Ordinal);
        var list = html[start..html.IndexOf("</ul>", start, StringComparison.Ordinal)];
        Assert.Contains("Knollensellerie", list, StringComparison.Ordinal);
        Assert.DoesNotContain("Senf", list, StringComparison.Ordinal);
        Assert.DoesNotContain("Weglassen", list, StringComparison.Ordinal);
        Assert.Matches("(?s)data-testid=\"left-out-fold\">.*?popovertarget=\"why-\\d+\"[^>]*>Senf</button>", html);
        Assert.Contains("Laktosefreie Sahne nur lauwarm verrühren.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_AsWritten_KeepsEveryLine()
    {
        var html = await PageAsync("?version=original");

        Assert.DoesNotContain("left-out-fold", html, StringComparison.Ordinal);
        Assert.Contains("Sahne und Senf verrühren.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CookingMode_DropsTheLineAndTheStepsMention()
    {
        var html = await PageAsync("/cook");

        Assert.Contains("data-testid=\"cook-left-out\">Weggelassen: Senf</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cook-check=\"1\"", html, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Sahne nur lauwarm verrühren.", html, StringComparison.Ordinal);
    }
}
