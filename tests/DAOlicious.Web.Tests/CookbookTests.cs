using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Cookbooks;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The printed cookbook (docs/features/printed-cookbook.md): what is in it, and what a gift keeps to itself.</summary>
public sealed class CookbookPageTests : IDisposable
{
    private const string Foreign = "https://www.example.org/rezepte/suppe/";
    private const string OwnPhoto = "/recipes/photo/0123456789abcdef0123456789abcdef.jpg";
    private const string SourcePhoto = "/recipe-images/suppe.jpg";
    private static readonly string[] InOrder = ["Rahmsuppe", "Kartoffelgratin", "Weitere Rezepte", "Allerlei"];

    private readonly TestDataDir _dir = new("dao-cookbook-");
    private readonly FakeRecipeQuery _query = new();
    private readonly RecipeExtrasStore _extras;
    private readonly BookFactory _factory;
    private readonly HttpClient _client;

    public CookbookPageTests()
    {
        var people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _extras = new RecipeExtrasStore(Path.Combine(_dir, "recipe-extras.json"));
        Add("gratin", "Kartoffelgratin", "manual", ["hauptgericht"], "Gratin backen.");
        Add("suppe", "Rahmsuppe", Foreign, ["vorspeise"], "Suppe kochen.", SourcePhoto);
        Add("kuchen", "Käsekuchen", "manual", ["dessert"], "Kuchen backen.");
        Add("ohne", "Allerlei", "manual", null, "Alles mischen.");
        _extras.SetFavorite("kuchen", false);
        _factory = new BookFactory(_query, people, _dir);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    private void Add(string id, string title, string source, string[]? tags, string step, string? image = null)
    {
        _query.Items.Add(new RecipeListItem(id, title, source, Verdict.Yellow, false, [], ImagePath: image, Tags: tags));
        _query.Setup(id, new RecipeDetail(
            id, title, source, Verdict.Yellow, false,
            [new("200 ml Sahne", "sahne", 200, "ml", "Supporting")],
            [new("Sahne", "supporting", "WellTolerated", [], false, "High", new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""), CanonicalName: "sahne")],
            [step], ImagePath: image, Tags: tags));
        _extras.SetFavorite(id, true);
    }

    private async Task<string> PageAsync() =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/cookbook", UriKind.Relative)));

    private async Task SaveAsync(params (string Name, string Value)[] fields)
    {
        using var answer = await _client.PostFormAsync("/cookbook", CookbookEndpoints.SavePath, fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));
        Assert.Equal("/cookbook", answer.Headers.Location?.OriginalString);
    }

    private async Task KeepAsync(string[] listed, string[] kept)
    {
        using var answer = await _client.PostFormAsync("/cookbook", CookbookEndpoints.RecipesPath,
            [.. listed.Select(id => KeyValuePair.Create(CookbookEndpoints.ListedField, id)), .. kept.Select(id => KeyValuePair.Create(CookbookEndpoints.RecipeField, id))]);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
    }

    private static int Sheets(string page) => page.Split("data-testid=\"menu-recipe\"").Length - 1;

    private static string Contents(string page)
    {
        var from = page[page.IndexOf("data-testid=\"cookbook-contents\"", StringComparison.Ordinal)..];
        return from[..from.IndexOf("data-testid=\"menu-recipe\"", StringComparison.Ordinal)];
    }

    [Fact]
    public async Task Book_HoldsTheFavourites_ByChapter_ThoseWithoutOneLast()
    {
        var page = await PageAsync();
        var contents = Contents(page);

        Assert.Equal(3, Sheets(page));
        Assert.DoesNotContain("Käsekuchen", page, StringComparison.Ordinal);
        var order = InOrder.Select(t => contents.IndexOf(t, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, order);
        Assert.Equal(order.Order(), order);
    }

    [Theory]
    [InlineData(false, null, false, SourcePhoto)]
    [InlineData(true, null, false, OwnPhoto)]
    [InlineData(true, "suppe", false, SourcePhoto)]
    [InlineData(false, null, true, SourcePhoto)]
    [InlineData(true, "suppe", true, SourcePhoto)]
    public async Task CardInTheRecipeList_ShowsTheBooksOwnCover(bool ownPhoto, string? cover, bool hiddenInTheList, string shown)
    {
        if (hiddenInTheList)
        {
            _query.HidesRed = true;
            var soup = _query.Items.FindIndex(r => r.Id == "suppe");
            _query.Items[soup] = _query.Items[soup] with { Verdict = Verdict.Red };
        }

        if (ownPhoto)
        {
            _extras.AddPhotos("gratin", [Path.GetFileName(OwnPhoto)]);
        }

        await SaveAsync(("purpose", "own"), ("title", "Bei uns"), ("cover", cover ?? ""));

        var card = await CardAsync();
        Assert.Contains($"src=\"{shown}\"", card, StringComparison.Ordinal);
        Assert.Contains("Bei uns", card, StringComparison.Ordinal);
        Assert.Contains($"src=\"{shown}\"", Cover(await PageAsync(), "cookbook-cover"), StringComparison.Ordinal);
    }

    [Fact]
    public void CoverPhoto_OfAGift_IsNeverSomeoneElsesPicture()
    {
        var source = new RecipeListSource(_query.Items, _extras.GetAll());
        string? CoverPhoto(Cookbook book)
        {
            using var scope = _factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<CookbookBuilder>().CoverPhoto(book, source, _query, ContentLanguage.Original);
        }

        Assert.Equal(SourcePhoto, CoverPhoto(new Cookbook()));
        Assert.Null(CoverPhoto(new Cookbook(Gift: true)));
        Assert.Null(CoverPhoto(new Cookbook(LeftOut: ["suppe"], Cover: "suppe")));
    }

    [Fact]
    public async Task ForUs_PrintsSubstituteVerdictNoteAndSource()
    {
        _extras.SetNote("suppe", "Mit viel Dill.");

        var page = await PageAsync();

        Assert.Contains("Laktosefreie Sahne", page, StringComparison.Ordinal);
        Assert.Contains("Kein medizinisches Versprechen", page, StringComparison.Ordinal);
        Assert.Contains("Mit viel Dill.", page, StringComparison.Ordinal);
        Assert.Contains("Suppe kochen.", page, StringComparison.Ordinal);
        Assert.Contains("example.org/rezepte/suppe", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Gift_SaysNothingAboutTheHousehold()
    {
        _extras.SetNote("gratin", "Luca bekommt Bauchweh.");
        _extras.SetTags("ohne", ["Laktosefrei für Luca"]);
        Assert.Contains("Laktosefrei für Luca", Contents(await PageAsync()), StringComparison.Ordinal);
        await SaveAsync(("purpose", CookbookEndpoints.Gift), ("title", " Für dich "), ("dedication", "Zum Einzug"));

        var page = await PageAsync();

        Assert.Contains("Für dich", page, StringComparison.Ordinal);
        Assert.Contains("Zum Einzug", page, StringComparison.Ordinal);
        Assert.Contains("Gratin backen.", page, StringComparison.Ordinal);
        Assert.Contains("Sahne", page, StringComparison.Ordinal);
        foreach (var hidden in new[] { "Laktosefreie Sahne", "Kein medizinisches Versprechen", "Mit Anpassung", "Bauchweh", "Laktosefrei für Luca" })
        {
            Assert.DoesNotContain(hidden, page, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Gift_LeadsToTheSteps_OfOtherPeoplesRecipes_WithTheirIngredients()
    {
        _query.Originals["suppe"] = _query.GetById("suppe")! with { Ingredients = [new("1 Lauch", "lauch", 1, null, "Supporting")] };
        await SaveAsync(("purpose", CookbookEndpoints.Gift));

        var page = await PageAsync();

        Assert.Equal(3, Sheets(page));
        Assert.DoesNotContain("Suppe kochen.", page, StringComparison.Ordinal);
        Assert.DoesNotContain(SourcePhoto, page, StringComparison.Ordinal);
        Assert.Contains("Lauch", page, StringComparison.Ordinal);
        Assert.Contains("cookbook-link__code", page, StringComparison.Ordinal);
        Assert.Contains("example.org/rezepte/suppe", page, StringComparison.Ordinal);
        Assert.Contains("Ein Rezept ist nicht von euch", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Gift_ShowsOnesOwnPhoto_AndNamesAPrintedBookInsteadOfItsSteps()
    {
        _extras.AddPhotos("suppe", [Path.GetFileName(OwnPhoto)]);
        _extras.SetBook("gratin", new BookReference("Kochen für alle", "A. Autor", "12"));
        await SaveAsync(("purpose", CookbookEndpoints.Gift));

        var page = await PageAsync();

        Assert.Contains(OwnPhoto, page, StringComparison.Ordinal);
        Assert.DoesNotContain("Gratin backen.", page, StringComparison.Ordinal);
        Assert.Contains("Kochen für alle", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Gift_LeavesOutWhatAnotherHouseholdWrote_AndItsPhotos()
    {
        var photo = Path.GetFileName(OwnPhoto);
        var sender = new RecipeSharedFrom("home", new DateOnly(2026, 12, 1), 0, 0);
        _extras.Receive("gratin", new RecipeExtras("gratin"), [photo], sender);
        _extras.Receive("suppe", new RecipeExtras("suppe"), [photo], sender);
        _extras.SetFavorite("gratin", true);
        _extras.SetFavorite("suppe", true);
        Assert.Equal(3, Sheets(await PageAsync()));
        await SaveAsync(("purpose", CookbookEndpoints.Gift));

        var page = await PageAsync();

        Assert.Equal(2, Sheets(page));
        Assert.DoesNotContain("Gratin backen.", page, StringComparison.Ordinal);
        Assert.DoesNotContain(OwnPhoto, page, StringComparison.Ordinal);
        Assert.Contains("Rahmsuppe", Contents(page), StringComparison.Ordinal);
        Assert.Contains("Ein Rezept von einem anderen Haushalt kommt nicht ins Buch.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cover_IsStoredOnlyWhenChosen()
    {
        Add("salat", "Salat", "manual", ["beilage"], "Mischen.", "/recipe-images/salat.jpg");
        Assert.Contains("<option value=\"\" selected>Rahmsuppe</option>", await PageAsync(), StringComparison.Ordinal);

        // Another field changed: the select is sent along with its first, unchosen entry.
        await SaveAsync(("title", "Unser Buch"), ("cover", ""));
        _extras.AddPhotos("salat", [Path.GetFileName(OwnPhoto)]);
        _extras.SetCover("salat", Path.GetFileName(OwnPhoto));
        Assert.Contains("<option value=\"\" selected>Salat</option>", await PageAsync(), StringComparison.Ordinal);

        await SaveAsync(("title", "Unser Buch"), ("cover", "suppe"));
        Assert.Contains("<option value=\"suppe\" selected>Rahmsuppe</option>", await PageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChosenCover_WithoutAPhotoInTheGift_IsKeptForUs()
    {
        Add("salat", "Salat", "manual", ["beilage"], "Mischen.", "/recipe-images/salat.jpg");
        Add("brot", "Brot", "manual", ["beilage"], "Backen.", "/recipe-images/brot.jpg");
        await SaveAsync(("cover", "suppe"), ("purpose", CookbookEndpoints.Gift));
        // The usual cover of the gift stands for the choice, so the next save sends it along.
        Assert.Contains("<option value=\"suppe\" selected>Brot</option>", await PageAsync(), StringComparison.Ordinal);

        await SaveAsync(("cover", "suppe"));

        Assert.Contains("<option value=\"suppe\" selected>Rahmsuppe</option>", await PageAsync(), StringComparison.Ordinal);
        Assert.Contains("\"cover\": \"suppe\"", await File.ReadAllTextAsync(Path.Combine(_dir, CookbookStore.FileName)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("own")]
    [InlineData(CookbookEndpoints.Gift)]
    public async Task ChosenCover_TakenOutOfTheBook_IsForgotten(string purpose)
    {
        Add("salat", "Salat", "manual", ["beilage"], "Mischen.", "/recipe-images/salat.jpg");
        Add("brot", "Brot", "manual", ["beilage"], "Backen.", "/recipe-images/brot.jpg");
        await SaveAsync(("cover", "suppe"), ("purpose", purpose));

        await KeepAsync(["suppe", "salat", "brot"], ["salat", "brot"]);

        Assert.DoesNotContain("value=\"suppe\" selected", await PageAsync(), StringComparison.Ordinal);
        Assert.Contains("<option value=\"\" selected>", await PageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChosenCover_WithASmallPhoto_MakesRoomForALargeOne_AndStaysChosen()
    {
        _ = RecipePhotoFilesTests.Store(_dir, "suppe.jpg", 600);
        await SaveAsync(("cover", "suppe"));

        // Nothing large at all: the drawing, on the card and on the sheet.
        Assert.Contains("menu-paper__art", Cover(await PageAsync(), "cookbook-cover"), StringComparison.Ordinal);
        Assert.Contains("menu-paper__art", await CardAsync(), StringComparison.Ordinal);

        Add("salat", "Salat", "manual", ["beilage"], "Mischen.", RecipePhotoFilesTests.Store(_dir, "salat.jpg", 1400));
        Add("brot", "Brot", "manual", ["dessert"], "Backen.", RecipePhotoFilesTests.Store(_dir, "brot.jpg", 1400));
        var page = await PageAsync();

        Assert.Contains("src=\"/recipe-images/salat.jpg\"", Cover(page, "cookbook-cover"), StringComparison.Ordinal);
        Assert.Contains("src=\"/recipe-images/salat.jpg\"", await CardAsync(), StringComparison.Ordinal);
        // The small one is not offered; the next save sends the choice along.
        Assert.Contains("<option value=\"suppe\" selected>Salat</option>", page, StringComparison.Ordinal);
        Assert.DoesNotContain(">Rahmsuppe</option>", page, StringComparison.Ordinal);
    }

    private async Task<string> CardAsync() => Cover(WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/recipes", UriKind.Relative))), "cookbook-card");

    /// <summary>The first sheet on a page, from the element with that test id on.</summary>
    private static string Cover(string page, string testId)
    {
        var from = page[page.IndexOf($"data-testid=\"{testId}\"", StringComparison.Ordinal)..];
        return from[..from.IndexOf("</section>", StringComparison.Ordinal)];
    }

    [Fact]
    public async Task ChosenCover_ThatIsAlsoTheUsualOneOfTheGift_StaysChosen()
    {
        Add("salat", "Salat", "manual", ["beilage"], "Mischen.", "/recipe-images/salat.jpg");
        Add("brot", "Brot", "manual", ["dessert"], "Backen.", "/recipe-images/brot.jpg");

        await SaveAsync(("cover", "salat"), ("purpose", CookbookEndpoints.Gift));

        // The soup's photo belongs to others, so the salad comes first in the gift. An empty value would drop the choice.
        Assert.Contains("<option value=\"salat\" selected>Salat</option>", await PageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LeftOut_StaysOut_AndANewFavouriteComesIn()
    {
        await KeepAsync(["gratin", "suppe", "ohne"], ["gratin", "ohne"]);
        // Marked on another phone after the list was opened.
        _extras.SetFavorite("kuchen", true);

        var page = await PageAsync();

        Assert.Equal(3, Sheets(page));
        Assert.Contains("Rezepte: 3 von 4", page, StringComparison.Ordinal);
        Assert.Contains("Käsekuchen", Contents(page), StringComparison.Ordinal);
        Assert.DoesNotContain("Rahmsuppe", Contents(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryRecipeLeftOut_KeepsTheChoiceButPrintsNothing()
    {
        await KeepAsync(["gratin", "suppe", "ohne"], []);

        var page = await PageAsync();

        Assert.Equal(0, Sheets(page));
        Assert.DoesNotContain("data-print", page, StringComparison.Ordinal);
        Assert.Contains("Rezepte: 0 von 3", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MoreThanTheBookHolds_IsSaid()
    {
        for (var i = 0; i < PrintedCookbook.MaxRecipes; i++)
        {
            Add($"r{i}", $"Rezept {i}", "manual", ["beilage"], "Kochen.");
        }

        var page = await PageAsync();

        Assert.Equal(PrintedCookbook.MaxRecipes, Sheets(page));
        Assert.Contains("Ins Buch passen 60 Rezepte.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipeList_LeadsToTheBook_WithoutShowingTheFavouritesFirst()
    {
        await SaveAsync(("title", "Lieblingsessen"));

        var list = await _client.GetStringAsync(new Uri("/recipes", UriKind.Relative));

        Assert.Contains("href=\"/cookbook\"", list, StringComparison.Ordinal);
        Assert.Contains("Lieblingsessen", list, StringComparison.Ordinal);
        Assert.Contains("href=\"/cookbook\"", await _client.GetStringAsync(new Uri("/recipes?favorites=1", UriKind.Relative)), StringComparison.Ordinal);
        foreach (var narrowed in new[] { "/recipes?q=Suppe", "/recipes?favorites=1&q=Suppe", "/recipes?favorites=1&time=30" })
        {
            Assert.DoesNotContain("href=\"/cookbook\"", await _client.GetStringAsync(new Uri(narrowed, UriKind.Relative)), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task WithoutFavourites_ThePageSaysHow_AndTheListLeadsToTheBook()
    {
        foreach (var recipe in _query.Items)
        {
            _extras.SetFavorite(recipe.Id, false);
        }

        Assert.Contains("Noch keine Favoriten", await PageAsync(), StringComparison.Ordinal);
        Assert.Contains("href=\"/cookbook\"", await _client.GetStringAsync(new Uri("/recipes?favorites=1", UriKind.Relative)), StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/cookbook\"", await _client.GetStringAsync(new Uri("/recipes", UriKind.Relative)), StringComparison.Ordinal);
    }

    private sealed class BookFactory(IRecipeQuery query, ProfileStore people, string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));
            _ = builder.UseSetting("Daolicious:ProfilesPath", people.FilePath);
            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.AddSingleton(query);
                var paths = (OpsPaths)services.Single(s => s.ServiceType == typeof(OpsPaths)).ImplementationInstance!;
                _ = services.Replace(ServiceDescriptor.Singleton(paths with { ImagesPath = Path.Combine(dir, "recipe-images") }));
            });
        }
    }
}

/// <summary>The parts of the cookbook that need no page.</summary>
public sealed class CookbookPartsTests
{
    [Theory]
    [InlineData("https://www.example.org/rezepte/suppe/", "example.org/rezepte/suppe")]
    [InlineData("http://example.org", "example.org")]
    [InlineData("example.org/a", "example.org/a")]
    public void Address_IsShownAsItIsTyped(string address, string typed) => Assert.Equal(typed, CookbookText.Typed(address));

    [Fact]
    public void Qr_IsSquareWithAQuietZone_AndLeftOutWhenTooLong()
    {
        var code = QrCode.Of("https://example.org/");

        Assert.NotNull(code);
        Assert.Equal(25 + 8, code.Side);
        // The first dark row is the top edge of two finder patterns, seven modules wide.
        Assert.StartsWith("M4 4h7v1h-7z", code.Path, StringComparison.Ordinal);
        Assert.Null(QrCode.Of("https://example.org/" + new string('a', 500)));
        Assert.Null(QrCode.Of(null));
    }

    [Fact]
    public void Chapter_IsTheAppsCategory_BeforeOnesOwnWords()
    {
        Assert.Equal("dessert", CookbookBuilder.ChapterOf(["omas liebling", "dessert"], ownWords: true));
        Assert.Equal("omas liebling", CookbookBuilder.ChapterOf(["omas liebling"], ownWords: true));
        Assert.Null(CookbookBuilder.ChapterOf(["omas liebling"], ownWords: false));
        Assert.Null(CookbookBuilder.ChapterOf([], ownWords: true));
    }

    [Fact]
    public void Store_KeepsTheBook_AndCutsLongTexts()
    {
        using var dir = new TestDataDir("dao-cookbook-store-");
        new CookbookStore(new HouseholdFolder(dir)).Change(b => b with { Title = "Unser Buch", LeftOut = ["a"] });
        var book = new CookbookStore(new HouseholdFolder(dir)).Get();

        Assert.Equal("Unser Buch", book.Title);
        Assert.Equal(["a"], book.LeftOut);
        Assert.False(book.Gift);
        Assert.Equal(new string('x', Cookbook.MaxTitle), Cookbook.Clean(new string('x', 200), Cookbook.MaxTitle));
        Assert.Null(Cookbook.Clean("  ", 10));
    }
}
