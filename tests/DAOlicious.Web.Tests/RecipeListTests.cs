using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>Search, filters and order of the recipe list, read from the URL (pure).</summary>
public sealed class RecipeListViewTests
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();

    private static readonly RecipeListItem[] Recipes =
    [
        new("gratin", "Kartoffelgratin", "", Verdict.Yellow, false, [], TotalTimeMinutes: 75, Ingredients: ["kartoffel", "sahne"]),
        new("pasta", "Pasta mit Zucchini", "", Verdict.Yellow, false, [], TotalTimeMinutes: 25, Ingredients: ["nudeln", "zucchini"]),
        new("huhn", "Hähnchen mit Reis", "", Verdict.Green, false, [], TotalTimeMinutes: null, Ingredients: ["huhn", "reis"]),
    ];

    private static RecipeListView View(string query) =>
        RecipeListView.From(new QueryCollection(QueryHelpersParse(query)));

    private static Dictionary<string, StringValues> QueryHelpersParse(string query) =>
        Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query);

    private static string[] Ids(RecipeListView view, IReadOnlyDictionary<string, RecipeExtras>? extras = null) =>
        [.. view.Apply(Recipes, extras ?? NoExtras).Select(r => r.Id)];

    [Fact]
    public void Default_IsBestFit_GreenFirst() =>
        Assert.Equal(["huhn", "gratin", "pasta"], Ids(new RecipeListView()));

    /// <summary>"Ungeprüft" comes after "Mit Anpassung" wherever the verdict decides (ADR 0074), whatever the titles say.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("?sort=zeit")]
    [InlineData("?sort=sterne")]
    [InlineData("?sort=saison")]
    [InlineData("?have=reis")]
    [InlineData("?pantry=1")]
    public void Order_PutsUncheckedBehindKnownSwaps(string query)
    {
        RecipeListItem[] recipes =
        [
            new("unchecked", "Auflauf", "", Verdict.Yellow, false, [], TotalTimeMinutes: 20, CanonicalNames: ["reis"], Unchecked: ["Sumach"]),
            new("swap", "Lasagne", "", Verdict.Yellow, false, [], TotalTimeMinutes: 20, CanonicalNames: ["reis"]),
            new("green", "Reispfanne", "", Verdict.Green, false, [], TotalTimeMinutes: 20, CanonicalNames: ["reis"]),
        ];

        PantryItem[] pantry = [new(ShoppingList.KeyOf("Reis"), "Reis", [], "other", new DateOnly(2026, 1, 5))];

        Assert.Equal(["green", "swap", "unchecked"], View(query).Apply(recipes, NoExtras, pantry: pantry).Select(r => r.Id));
    }

    [Fact]
    public void Search_FindsByIngredient() =>
        Assert.Equal(["gratin"], Ids(View("?q=sahne")));

    [Fact]
    public void TimeFilter_DropsSlowAndUnknown() =>
        Assert.Equal(["pasta"], Ids(View("?time=30")));

    [Fact]
    public void SortByTime_PutsUnknownLast() =>
        Assert.Equal(["pasta", "gratin", "huhn"], Ids(View("?sort=zeit")));

    [Fact]
    public void SortByTitle_IsAlphabetical() =>
        Assert.Equal(["huhn", "gratin", "pasta"], Ids(View("?sort=az")));

    [Fact]
    public void Favorites_OnlyMarked()
    {
        var extras = new Dictionary<string, RecipeExtras> { ["pasta"] = new("pasta", Favorite: true) };
        Assert.Equal(["pasta"], Ids(View("?favorites=1"), extras));
    }

    [Theory]
    [InlineData("?time=abc", null)]
    [InlineData("?time=-5", null)]
    [InlineData("?time=9999", null)]
    [InlineData("?time=30", 30)]
    public void InvalidTime_IsIgnored(string query, int? expected) =>
        Assert.Equal(expected, View(query).MaxMinutes);

    [Fact]
    public void Url_RoundTrips_AndLeavesDefaultsOut()
    {
        var view = new RecipeListView("Käse & Brot", ShowRed: true, MaxMinutes: 30, OnlyFavorites: true, Sort: RecipeSort.Time);

        Assert.Equal(view, View(view.Url()[RecipeListView.Page.Length..]));
        Assert.Equal("/recipes", new RecipeListView().Url());
        Assert.Equal(2, view.FilterCount);
    }

    [Fact]
    public void LongQuery_IsCut() =>
        Assert.Equal(RecipeListView.MaxQueryLength, View("?q=" + new string('a', 500)).Query!.Length);
}

/// <summary>Favourites and other own additions in recipe-extras.json.</summary>
public sealed class RecipeExtrasStoreTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-extras-");

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Favorite_IsStored_AndEmptyEntriesAreDropped()
    {
        var path = Path.Combine(_dir, RecipeExtrasStore.FileName);
        var store = new RecipeExtrasStore(path);
        Assert.False(store.Get("a").Favorite);

        store.SetFavorite("a", true);
        store.SetFavorite("b", true);
        Assert.True(new RecipeExtrasStore(path).Get("a").Favorite);

        store.SetFavorite("a", false);
        Assert.Equal(["b"], new RecipeExtrasStore(path).GetAll().Keys);
    }
}

/// <summary>Recipe list page and favourite endpoint end to end.</summary>
public sealed partial class RecipeListEndpointTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-list-");
    private readonly ListQuery _query = new();
    /// <summary>The extras store behind the app.</summary>
    internal RecipeExtrasStore Extras { get; }
    private readonly ListFactory _factory;
    /// <summary>Client without auto-redirect, for other endpoint tests on the same fake recipes.</summary>
    internal HttpClient Client { get; }

    public RecipeListEndpointTests()
    {
        Extras = new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName));
        _query.Setup("gratin", new RecipeDetail(
            "gratin", "Kartoffelgratin", "manual", Verdict.Yellow, false,
            [new("200 ml Sahne", "sahne", 200, "ml", "Supporting")], [], [], TotalTimeMinutes: 75, Tags: ["beilage"]));
        _query.Setup("pasta", new RecipeDetail(
            "pasta", "Pasta mit Zucchini", "manual", Verdict.Green, false,
            [new("1 Zucchini", "zucchini", 1, null, "Defining")], [], ["Zucchini in Scheiben schneiden.", "Kurz anbraten."], TotalTimeMinutes: 25, Tags: ["hauptgericht"]));
        _factory = new ListFactory(_query, Extras, new RecipePhotoStore(Path.Combine(_dir, RecipePhotoStore.FolderName)));
        Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    /// <summary>Services of the app under test (e.g. the profile store).</summary>
    internal IServiceProvider Services => _factory.Services;

    /// <summary>Adds or replaces a fake recipe.</summary>
    internal void Setup(RecipeDetail detail) => _query.Setup(detail.Id, detail);

    /// <summary>The same app with another importer, for what follows a finished job.</summary>
    internal WebApplicationFactory<Program> With(IRecipeImporter importer) => _factory.WithWebHostBuilder(builder =>
        builder.ConfigureServices(services => services.RemoveAll<IRecipeImporter>().AddSingleton(importer)));

    /// <summary>Antiforgery token from a page.</summary>
    internal async Task<string> TokenAsync(string url) =>
        await Client.TokenAsync(url);

    /// <summary>Posts a form with the token.</summary>
    internal async Task<HttpResponseMessage> PostAsync(string url, string token, params (string Key, string Value)[] fields)
    {
        using var form = new FormUrlEncodedContent(
            [new(PageForm.TokenField, token), .. fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value))]);
        return await Client.PostAsync(new Uri(url, UriKind.Relative), form);
    }

    [GeneratedRegex("class=\"row__title\">([^<]+)<")]
    private static partial Regex TitlePattern();

    private async Task<string[]> TitlesAsync(string url)
    {
        var html = await Client.GetStringAsync(new Uri(url, UriKind.Relative));
        // Only the list itself: the cookbook's card above it has rows too.
        var list = html.IndexOf("data-results", StringComparison.Ordinal);
        return list < 0 ? [] : [.. TitlePattern().Matches(html[list..]).Select(m => m.Groups[1].Value)];
    }

    [Fact]
    public async Task Search_WithTypo_FindsRecipe() =>
        Assert.Equal(["Kartoffelgratin"], await TitlesAsync("/recipes?q=kartofel"));

    [Fact]
    public async Task Search_WithoutHit_SaysSo()
    {
        var html = await Client.GetStringAsync(new Uri("/recipes?q=gibtsnicht", UriKind.Relative));

        Assert.Contains("Nichts gefunden", html, StringComparison.Ordinal);
        Assert.Contains("value=\"gibtsnicht\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Favorite_Post_MarksRecipe_AndFilterShowsIt()
    {
        var page = await Client.GetStringAsync(new Uri("/recipe/pasta", UriKind.Relative));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["recipeId"] = "pasta",
            ["favorite"] = "true",
            [PageForm.TokenField] = PageForm.TokenIn(page),
        });

        var resp = await Client.PostAsync(new Uri("/recipes/favorite", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/recipe/pasta", resp.Headers.Location?.OriginalString);
        Assert.True(Extras.Get("pasta").Favorite);
        Assert.Equal(["Pasta mit Zucchini"], await TitlesAsync("/recipes?favorites=1"));
        Assert.Contains("aria-pressed=\"true\"", await Client.GetStringAsync(new Uri("/recipe/pasta", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALikedDish_ComesFirst_ButNotInAChosenOrder()
    {
        Setup(new RecipeDetail("aubergine", "Auberginenpfanne", "manual", Verdict.Green, false,
            [new("1 Aubergine", "aubergine", 1, null, "Defining")], [], [], TotalTimeMinutes: 30, Tags: ["hauptgericht"]));
        Assert.Equal(["Auberginenpfanne", "Pasta mit Zucchini", "Kartoffelgratin"], await TitlesAsync("/recipes"));

        Extras.SetFavorite("pasta", true);
        Extras.SetFavorite("gratin", true);

        // The heart moves the pasta up; the gratin stays behind every dish that suits as it is.
        Assert.Equal(["Pasta mit Zucchini", "Auberginenpfanne", "Kartoffelgratin"], await TitlesAsync("/recipes"));
        Assert.Equal(["Auberginenpfanne", "Kartoffelgratin", "Pasta mit Zucchini"], await TitlesAsync("/recipes?sort=az"));
    }

    [Fact]
    public async Task Favorite_WithoutToken_IsRejected()
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["recipeId"] = "pasta", ["favorite"] = "true" });

        var resp = await Client.PostAsync(new Uri("/recipes/favorite", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.False(Extras.Get("pasta").Favorite);
    }

    [Fact]
    public async Task Categories_Post_StoresOwnChoice_AndFilterUsesIt()
    {
        Assert.Equal(["Pasta mit Zucchini"], await TitlesAsync("/recipes?category=hauptgericht"));
        var page = await Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));
        Assert.Contains("href=\"/recipes?category=beilage\"", page, StringComparison.Ordinal);

        var resp = await PostTagsAsync(page, ("tag", "hauptgericht"), ("own", " Grillabend ,  "));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(["hauptgericht", "Grillabend"], Extras.Get("gratin").Tags);
        Assert.Equal(["Kartoffelgratin", "Pasta mit Zucchini"], await TitlesAsync("/recipes?category=hauptgericht&sort=az"));
        Assert.Equal(["Kartoffelgratin"], await TitlesAsync("/recipes?category=grillabend"));
    }

    [Fact]
    public async Task Categories_SameAsSuggestion_OrReset_StoresNothing()
    {
        var page = await Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));
        _ = await PostTagsAsync(page, ("tag", "beilage"));
        Assert.Null(Extras.Get("gratin").Tags);

        _ = await PostTagsAsync(page, ("tag", "dessert"));
        Assert.Equal(["dessert"], Extras.Get("gratin").Tags);

        _ = await PostTagsAsync(page, ("reset", "true"));
        Assert.Null(Extras.Get("gratin").Tags);
    }

    [Fact]
    public async Task Note_Post_IsShown_Searchable_AndDeletable()
    {
        var page = await Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));
        var token = PageForm.TokenIn(page);
        using var save = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["recipeId"] = "gratin",
            ["note"] = "  Mit Gruyère überbacken\r\nweniger Salz ",
            [PageForm.TokenField] = token,
        });

        var resp = await Client.PostAsync(new Uri("/recipes/note", UriKind.Relative), save);

        Assert.Equal("/recipe/gratin#notiz", resp.Headers.Location?.OriginalString);
        Assert.Equal("Mit Gruyère überbacken\nweniger Salz", Extras.Get("gratin").Note);
        Assert.Contains("weniger Salz", await Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative)), StringComparison.Ordinal);
        Assert.Equal(["Kartoffelgratin"], await TitlesAsync("/recipes?q=gruyere"));

        using var delete = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["recipeId"] = "gratin",
            ["note"] = "egal",
            ["delete"] = "true",
            [PageForm.TokenField] = token,
        });
        _ = await Client.PostAsync(new Uri("/recipes/note", UriKind.Relative), delete);
        Assert.Null(Extras.Get("gratin").Note);
    }

    private async Task<HttpResponseMessage> PostTagsAsync(string page, params (string Key, string Value)[] fields)
    {
        using var form = new FormUrlEncodedContent(
            [new("recipeId", "gratin"), new(PageForm.TokenField, PageForm.TokenIn(page)),
             .. fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value))]);
        return await Client.PostAsync(new Uri("/recipes/categories", UriKind.Relative), form);
    }

    /// <summary>Fake DB whose list mirrors the stored details (the shared fake has an empty list).</summary>
    private sealed class ListQuery : IRecipeQuery
    {
        private readonly Dictionary<string, RecipeDetail> _db = [with(StringComparer.Ordinal)];

        public void Setup(string id, RecipeDetail detail) => _db[id] = detail;

        public RecipeDetail? GetById(string id, ContentLanguage? language = null) => _db.GetValueOrDefault(id);

        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) =>
        [
            .. _db.Values
                .Where(d => !filter.HideRed || d.Verdict != Verdict.Red)
                .Select(d => new RecipeListItem(
                    d.Id, d.Title, d.SourceUrl, d.Verdict, d.HasUnfixableCore, [], d.HasLegacyFlags, d.ImagePath,
                    d.TotalTimeMinutes, [.. d.Ingredients.Select(i => i.CanonicalName)], d.Tags)),
        ];
    }

    private sealed class ListFactory(IRecipeQuery query, RecipeExtrasStore extras, RecipePhotoStore photos) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));

            _ = builder.ConfigureServices(services =>
            {
                // Profiles of their own per test, next to the extras: tests that change a person do not leak.
                _ = services.RemoveAll<ProfileStore>();
                _ = services.AddSingleton(new ProfileStore(Path.Combine(Path.GetDirectoryName(extras.FilePath)!, "profiles.json")));
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.RemoveAll<RecipeExtrasStore>();
                _ = services.RemoveAll<RecipePhotoStore>();
                _ = services.AddSingleton(photos);
                _ = services.RemoveAll<RecipeVoiceStore>();
                _ = services.AddSingleton(new RecipeVoiceStore(new HouseholdFolder(Path.GetDirectoryName(extras.FilePath)!)));
                _ = services.AddSingleton(query);
                _ = services.AddSingleton(extras);
            });
        }
    }
}
