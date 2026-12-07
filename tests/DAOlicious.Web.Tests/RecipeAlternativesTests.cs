using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Suits instead": green recipes of the same category on yellow and red recipes.</summary>
public sealed class RecipeAlternativesTests : IDisposable
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();
    private static readonly string[] Main = ["hauptgericht"];

    private static RecipeListItem Item(string id, string title, Verdict verdict, string[] tags, string[]? names = null) =>
        new(id, title, "", verdict, false, [], Tags: tags, CanonicalNames: names ?? []);

    private static readonly RecipeListItem[] Recipes =
    [
        Item("shakshuka", "Shakshuka", Verdict.Red, Main),
        Item("dal", "Linsen-Dal", Verdict.Green, ["hauptgericht", "suppe"]),
        Item("risotto", "Kürbisrisotto", Verdict.Green, Main),
        Item("curry", "Gemüsecurry", Verdict.Green, Main, ["koriander"]),
        Item("gratin", "Kartoffelgratin", Verdict.Yellow, Main),
        Item("kuchen", "Apfelkuchen", Verdict.Green, ["dessert"]),
        Item("pasta", "Pasta", Verdict.Green, Main),
    ];

    private static readonly PersonProfile Kim = new("k", "Kim", IntoleranceSettings.Default, ["Koriander"]);

    private static string[] Ids(IReadOnlyList<RecipeListItem> items) => [.. items.Select(r => r.Id)];

    [Theory]
    [InlineData(Verdict.Green, false)]
    [InlineData(Verdict.Yellow, true)]
    [InlineData(Verdict.Red, true)]
    public void Offered_OnlyOnYellowAndRed(Verdict verdict, bool expected) =>
        Assert.Equal(expected, RecipeAlternatives.Offered(verdict));

    [Fact]
    public void Pick_GreenOfTheSameCategory_MostSharedFirst_AtMostThree()
    {
        string[] tags = ["hauptgericht", "suppe"];

        var picked = RecipeAlternatives.Pick("shakshuka", tags, Recipes, NoExtras, []);

        // Dal shares two categories; the others one each, A to Z. Not the yellow gratin, not the dessert.
        Assert.Equal(["dal", "curry", "risotto"], Ids(picked));
    }

    [Fact]
    public void Pick_LeavesOutTheRecipeItself()
    {
        var picked = RecipeAlternatives.Pick("dal", Main, Recipes, NoExtras, [], max: 10);

        Assert.DoesNotContain("dal", Ids(picked));
    }

    [Fact]
    public void Pick_WithoutCategory_OffersNothing() =>
        Assert.Empty(RecipeAlternatives.Pick("shakshuka", [], Recipes, NoExtras, []));

    [Fact]
    public void Pick_PutsRecipesSomeoneDislikesLast()
    {
        var picked = RecipeAlternatives.Pick("shakshuka", Main, Recipes, NoExtras, [Kim], max: 4);

        Assert.Equal(["risotto", "dal", "pasta", "curry"], Ids(picked));
    }

    [Fact]
    public void Pick_HouseholdCategoriesWin_DeletedAndNotToleratedDrop()
    {
        var extras = new Dictionary<string, RecipeExtras>
        {
            ["kuchen"] = new("kuchen", Favorite: true, Tags: ["Hauptgericht"]),
            ["dal"] = new("dal", DeletedAt: DateTimeOffset.UnixEpoch),
            ["risotto"] = new("risotto", Tried: [new TriedEntry("k", false, new DateOnly(2026, 12, 1))]),
            ["pasta"] = new("pasta", Tried: [new TriedEntry("someone-else", false, new DateOnly(2026, 12, 1))]),
        };

        var picked = RecipeAlternatives.Pick("shakshuka", Main, Recipes, extras, [Kim with { Dislikes = null }]);

        // Kuchen counts as main dish now and is a favourite; dal is deleted; Kim did not tolerate
        // the risotto; a "no" from someone outside the party does not count.
        Assert.Equal(["kuchen", "curry", "pasta"], Ids(picked));
    }

    [Fact]
    public void Pick_SkipsLegacyRows_WhenThePartyNeedsTheFullFlags()
    {
        RecipeListItem[] recipes = [Item("dal", "Linsen-Dal", Verdict.Green, Main) with { HasLegacyFlags = true }, Recipes[2]];

        Assert.Equal(["risotto"], Ids(RecipeAlternatives.Pick("shakshuka", Main, recipes, NoExtras, [], needsFullFlags: true)));
        Assert.Equal(["risotto", "dal"], Ids(RecipeAlternatives.Pick("shakshuka", Main, recipes, NoExtras, [])));
    }

    // --- Recipe page ---------------------------------------------------------------------

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-alternatives-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileTestFactory _factory;

    public RecipeAlternativesTests()
    {
        var store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = store.Save(null, "Kim", IntoleranceSettings.Default, ["Koriander"]);
        _query.Items.AddRange(Recipes);
        _query.Setup("shakshuka", new RecipeDetail(
            "shakshuka", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "tomate", 4, null, "Defining")],
            [new("Tomate", "defining", "Avoid", [], false, "None", null, CanonicalName: "tomate")],
            [], Tags: Main));
        _query.Setup("dal", new RecipeDetail(
            "dal", "Linsen-Dal", "manual", Verdict.Green, false,
            [new("200 g rote Linsen", "rote linse", 200, "g", "Defining")], [], [], Tags: Main));
        _factory = new ProfileTestFactory(_query, store);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task RedRecipePage_LinksGreenAlternatives()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/recipe/shakshuka", UriKind.Relative));

        Assert.Contains("alternatives-heading", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/risotto\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/recipe/gratin\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RedRecipePage_ShowsTheTasteNote_LikeTheList()
    {
        _ = _query.Items.RemoveAll(r => r.Id is "dal" or "risotto" or "pasta");
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/recipe/shakshuka", UriKind.Relative));

        Assert.Contains("href=\"/recipe/curry\"", html, StringComparison.Ordinal);
        Assert.Contains("row__taste", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GreenRecipePage_HasNoAlternatives()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/recipe/dal", UriKind.Relative));

        Assert.DoesNotContain("alternatives-heading", html, StringComparison.Ordinal);
    }
}
