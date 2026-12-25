using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>"From the web" below a searched dish: which names show, and that a tap imports one (ADR 0094).</summary>
public sealed class WebRecipeSearchTests
{
    private static readonly WebRecipe[] Portal =
    [
        Recipe("Sommer Lasagne"), Recipe("Kürbis Lasagne mit Feta"), Recipe("Lasagne al Forno"),
        Recipe("Lasagnesuppe"), Recipe("Rösti"), Recipe("Tomatensuppe"), Recipe("Hummus mit Za'atar"),
    ];

    [Fact]
    public void ThePlainDish_ComesBeforeItsVariations() =>
        Assert.Equal(
            ["Lasagne al Forno", "Sommer Lasagne", "Kürbis Lasagne mit Feta", "Lasagnesuppe"], Found("Lasagne"));

    [Theory]
    [InlineData("kuerbislasagne", "Kürbis Lasagne mit Feta")]
    [InlineData("Rosti", "Rösti")]
    [InlineData("tomtaensuppe", "Tomatensuppe")]
    [InlineData("zaatar", "Hummus mit Za'atar")]
    [InlineData("za'atar", "Hummus mit Za'atar")]
    public void SpellingsAndTypos_StillFindIt(string typed, string title) => Assert.Equal([title], Found(typed));

    [Fact]
    public void AChanceMatchAcrossTwoWords_DoesNotHideWhatWasMeant() =>
        Assert.Equal(["Lasagne"], Search([Recipe("Klas Angelika"), Recipe("Lasagne")], new FakeRecipeQuery()).For("lasange").Select(r => r.Title));

    [Theory]
    [InlineData(null)]
    [InlineData("la")]
    [InlineData("  ")]
    [InlineData("???")]
    [InlineData("Königsberger Klopse")]
    public void NothingToSearch_OrNoMatch_ShowsNothing(string? typed) => Assert.Empty(Found(typed));

    [Fact]
    public void ARecipeTheHouseholdHas_IsLeftOut_AndTheListStaysShort()
    {
        var recipes = new FakeRecipeQuery();
        recipes.Setup("Suppe 0", TestData.MakeDetail("Suppe 0", Verdict.Green));
        WebRecipe[] soups = [.. Enumerable.Range(0, 9).Select(i => Recipe($"Suppe {i}"))];

        Assert.Equal(
            ["Suppe 1", "Suppe 2", "Suppe 3", "Suppe 4", "Suppe 5"], Search(soups, recipes).For("suppe").Select(r => r.Title));
    }

    [Fact]
    public void ARecipeInTheTrash_IsOfferedAgain()
    {
        using var dir = new TestDataDir("dao-web-");
        var recipes = new FakeRecipeQuery();
        recipes.Setup("Rösti", TestData.MakeDetail("Rösti", Verdict.Green));
        var extras = new RecipeExtrasStore(Path.Combine(dir, RecipeExtrasStore.FileName));
        var search = Search(Portal, recipes, extras: extras);
        Assert.Empty(search.For("rösti"));

        extras.SetDeleted("Rösti", DateTimeOffset.UnixEpoch);

        Assert.Equal(["Rösti"], search.For("rösti").Select(r => r.Title));
    }

    [Fact]
    public void WithTheNightlySearchOff_StoredNamesAreNotUsed()
    {
        var search = Search(Portal, new FakeRecipeQuery(), on: false);

        Assert.Empty(search.For("lasagne"));
        Assert.Null(search.AddressOf("Rösti"));
    }

    [Theory]
    [InlineData("Käse-Spätzle", "kase spatzle")]
    [InlineData("Boeuf à la Crème Brûlée", "bouf a la creme brulee")]
    [InlineData("Süsse Grüsse, 2 Stück", "susse grusse 2 stuck")]
    public void TheIngest_FoldsNamesLikeTheSearch(string name, string words) =>
        // Same pairs as test_web_recipes.py: the ingest stores the words, the app folds what is typed.
        Assert.Equal(words, string.Join(' ', RecipeSearch.Parse(name).Words));

    [Fact]
    public async Task ASearch_ShowsThem_AndATapImportsTheStoredAddress()
    {
        using var dir = new TestDataDir("dao-web-");
        await using var factory = new Factory(dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var page = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri("/recipes?q=lasagne", UriKind.Relative)));
        using var answer = await client.PostFormAsync("/recipes?q=lasagne", NewFindEndpoints.ImportPath, [new("id", "Sommer Lasagne")]);

        Assert.Contains("data-testid=\"web-recipes\"", page, StringComparison.Ordinal);
        Assert.Contains("Kürbis Lasagne mit Feta", page, StringComparison.Ordinal);
        var job = Assert.Single(
            factory.Services.GetRequiredService<IImportJobScheduler>().Recent(10), j => j.Kind == ImportJobKind.Recipe);
        Assert.Equal("https://example.org/Sommer Lasagne", job.Url);
        Assert.Equal($"/import/status/{job.Id}", answer.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("https://fooby.ch/de/rezepte/18229/lasagne-al-forno", "https://recipecontent.fooby.ch/rezeptbilder/rms_data/18229/3_2_480_320.jpeg")]
    [InlineData("https://example.org/de/rezepte/18229/lasagne", null)]
    [InlineData("https://fooby.ch/de/kochstudio/18229/lasagne", null)]
    public void ThePicture_FollowsFromTheNumber_OnlyWhereItIsKnown(string address, string? picture)
    {
        var found = WebRecipePicture.Of(new WebRecipe("id", address, "Fooby", "Lasagne"));

        Assert.Equal(picture, found);
        Assert.StartsWith(WebRecipePicture.Hosts, found ?? WebRecipePicture.Hosts, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/recipes?q=lasagne", "Nichts Passendes in euren Rezepten")]
    [InlineData("/recipes?q=lasagne&showRed=true", "Nichts in euren Rezepten")]
    public async Task WithoutOwnHits_TheTitleOnlySaysWhatWasSearched(string address, string title)
    {
        // Without "All" a red recipe of the household stays hidden: saying there is none would be wrong.
        using var dir = new TestDataDir("dao-web-");
        var recipes = new FakeRecipeQuery();
        recipes.Items.Add(new RecipeListItem("roesti", "Rösti", "manual", Verdict.Green, false, []));
        await using var factory = new Factory(dir, recipes);
        using var client = factory.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(address, UriKind.Relative)));

        Assert.Contains($">{title}<", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Versuch ein anderes Wort", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/recipes")]
    [InlineData("/recipes?q=lasagne&time=30")]
    public async Task WithoutASearch_OrWithAFilter_NothingShows(string address)
    {
        using var dir = new TestDataDir("dao-web-");
        await using var factory = new Factory(dir);
        using var client = factory.CreateClient();

        var page = await client.GetStringAsync(new Uri(address, UriKind.Relative));

        Assert.DoesNotContain("data-testid=\"web-recipes\"", page, StringComparison.Ordinal);
    }

    private static IEnumerable<string> Found(string? typed) =>
        Search(Portal, new FakeRecipeQuery()).For(typed).Select(r => r.Title);

    private static WebRecipeSearch Search(WebRecipe[] all, FakeRecipeQuery recipes, bool on = true, RecipeExtrasStore? extras = null) =>
        new(
            new Stored(all), recipes,
            extras ?? new RecipeExtrasStore(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), RecipeExtrasStore.FileName)),
            Options.Create(new RecipeImportOptions { DiscoverRecipes = on }), NullLogger<WebRecipeSearch>.Instance);

    private static WebRecipe Recipe(string title) => new(title, $"https://example.org/{title}", "Fooby", title);

    private sealed class Stored(WebRecipe[] all) : IWebRecipes
    {
        public IReadOnlyList<WebRecipe> All() => all;

        public IReadOnlyList<WebRecipe> Holding(IReadOnlyList<string> words) =>
            [.. all.Where(r => words.Count > 0 && words.All(w =>
                RecipeSearch.Normalize(r.Title).Replace(" ", "", StringComparison.Ordinal).Contains(w, StringComparison.Ordinal)))];

        public WebRecipe? Find(string id) => all.FirstOrDefault(r => r.Id == id);
    }

    private sealed class Factory(string dir, FakeRecipeQuery? recipes = null) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"))
                .UseSetting("Daolicious:Ingest:DiscoverRecipes", "true")
                .ConfigureTestServices(services =>
                {
                    _ = services.AddTransient<IRecipeQuery>(_ => recipes ?? new FakeRecipeQuery());
                    _ = services.AddTransient<IRecipeImporter>(_ => new FakeRecipeImporter());
                    _ = services.AddTransient<IWebRecipes>(_ => new Stored(Portal));
                });
    }
}
