using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace DAOlicious.Web.Tests;

/// <summary>Tastes on the recipe list (ADR 0006): a note per row and "only what everyone likes".</summary>
public sealed class TasteListTests : IDisposable
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();

    private static readonly RecipeListItem[] Recipes =
    [
        new("salat", "Griechischer Salat", "", Verdict.Yellow, false, [], CanonicalNames: ["feta", "schwarze olive", "olivenöl"]),
        new("dal", "Linsen-Dal", "", Verdict.Green, false, [], CanonicalNames: ["rote linse", "koriander"]),
        new("reis", "Gemüsereis", "", Verdict.Green, false, [], CanonicalNames: ["reis", "olivenöl"]),
        new("alt", "Altes Rezept", "", Verdict.Green, false, []),
        new("curry", "Scharfes Curry", "", Verdict.Green, false, [], CanonicalNames: ["reis", "chilischote"], Hot: true),
    ];

    private static readonly PersonProfile Robin = new("r", "Robin", IntoleranceSettings.Default, ["Oliven"]);
    private static readonly PersonProfile Kim = new("k", "Kim", IntoleranceSettings.Default, ["Koriander"]);
    private static readonly PersonProfile Alex = new("a", "Alex", IntoleranceSettings.Default);
    private static readonly PersonProfile Lina = new("l", "Lina", IntoleranceSettings.Default) { Mild = true };

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-taste-list-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public TasteListTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = _store.Save(null, "Robin", IntoleranceSettings.Default, ["Oliven"]);
        _query.Items.AddRange(Recipes);
        _factory = new ProfileTestFactory(_query, _store);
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

    private static string[] Ids(string query, IReadOnlyList<PersonProfile>? people) =>
        [.. RecipeListView.From(new QueryCollection(QueryHelpers.ParseQuery(query)))
            .Apply(Recipes, NoExtras, people).Select(r => r.Id).Order(StringComparer.Ordinal)];

    [Fact]
    public void Tastes_NamePersonAndDislike_PerRecipe()
    {
        var notes = RecipeListView.Tastes(Recipes[0], [Robin, Kim, Alex]);

        Assert.Equal([new TasteNote("Robin", "Oliven", "schwarze olive")], notes);
        Assert.Equal("Kim", Assert.Single(RecipeListView.Tastes(Recipes[1], [Robin, Kim])).Person);
        Assert.Empty(RecipeListView.Tastes(Recipes[2], [Robin, Kim]));
        Assert.Empty(RecipeListView.Tastes(Recipes[3], [Robin, Kim]));
        Assert.Empty(RecipeListView.Tastes(Recipes[0], [Alex]));
    }

    [Fact]
    public void Notes_AddOneHotNote_PerPersonWhoLikesItMild()
    {
        Assert.Equal([new TasteNote("Lina", "", "", Hot: true)], RecipeListView.Notes(Recipes[4], [Robin, Lina, Alex]));
        Assert.Empty(RecipeListView.Notes(Recipes[4], [Robin, Alex]));
        Assert.Empty(RecipeListView.Notes(Recipes[2], [Lina]));
        Assert.Equal(RecipeListView.Tastes(Recipes[0], [Robin, Lina]), RecipeListView.Notes(Recipes[0], [Robin, Lina]));
        Assert.True(RecipeListView.AnyNotes([Alex, Lina]));
        Assert.False(RecipeListView.AnyNotes([Alex]));
    }

    [Fact]
    public void OnlyLiked_KeepsHotRecipes_ForSomeoneWhoLikesItMild() =>
        Assert.Contains("curry", Ids("?schmeckt=1", [Lina]));

    [Theory]
    [InlineData("?schmeckt=1", new[] { "alt", "curry", "reis" })]
    [InlineData("", new[] { "alt", "curry", "dal", "reis", "salat" })]
    public void OnlyLiked_DropsRecipesSomeoneOfThePartyDoesNotLike(string query, string[] expected) =>
        Assert.Equal(expected, Ids(query, [Robin, Kim]));

    [Fact]
    public void OnlyLiked_ForAPartyWithoutDislikes_KeepsEverything() =>
        Assert.Equal(["alt", "curry", "dal", "reis", "salat"], Ids("?schmeckt=1", [Alex]));

    [Fact]
    public void OnlyLiked_RoundTripsThroughTheUrl_AndCountsAsFilter()
    {
        var view = new RecipeListView(OnlyLiked: true);

        Assert.Equal("/?schmeckt=1", view.Url());
        Assert.Equal(1, view.FilterCount);
        Assert.False(view.WithoutFilters().OnlyLiked);
    }

    [Fact]
    public async Task ListPage_ShowsTheNote_AndOffersTheFilter_WithoutChangingTheVerdict()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("Robin mag Oliven nicht", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("class=\"row__taste\"").Length);
        Assert.Contains("name=\"schmeckt\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/salat\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListPage_OnlyLiked_HidesTheRecipe_AndShowsTheChip()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/?schmeckt=1", UriKind.Relative));

        Assert.DoesNotContain("href=\"/recipe/salat\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/reis\"", html, StringComparison.Ordinal);
        Assert.Contains("Schmeckt allen entfernen", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListPage_WithoutDislikes_HasNoNoteAndNoFilter()
    {
        var robin = _store.GetAll().Single(p => p.Name == "Robin");
        _ = _store.Save(robin.Id, "Robin", IntoleranceSettings.Default, []);
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.DoesNotContain("row__taste", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"schmeckt\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListPage_MarksTheHotRecipe_ForSomeoneWhoLikesItMild()
    {
        var robin = _store.GetAll().Single(p => p.Name == "Robin");
        _ = _store.Save(robin.Id, "Robin", IntoleranceSettings.Default, [], mild: true);
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("Scharf für Robin", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("class=\"row__taste\"").Length);
        Assert.DoesNotContain("name=\"schmeckt\"", html, StringComparison.Ordinal);
    }
}
