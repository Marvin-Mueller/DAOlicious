using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Tastes per person (ADR 0006): stored in the profile, shown as a note on the recipe page.</summary>
public sealed class TasteTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-tastes-");
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public TasteTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = _store.Save(null, "Robin", IntoleranceSettings.Default, ["Oliven", "Koriander"]);
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients =
            [
                new RecipeIngredientDto("200 g Feta", "feta", 200, "g", "Defining"),
                new RecipeIngredientDto("50 g schwarze Oliven", "schwarze olive", 50, "g", "Supporting"),
                new RecipeIngredientDto("2 EL Olivenöl", "olivenöl", 2, "EL", "Supporting"),
            ],
        });
        _factory = new ProfileTestFactory(_query, _store);
    }

    /// <summary>A missing file starts with "Standard"; Robin is the second person.</summary>
    private PersonProfile Robin() => _store.GetAll().Single(p => p.Name == "Robin");

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        _dir.Dispose();
    }

    [Fact]
    public async Task RecipePage_ShowsTasteNote_WithTheRecipeLine_AndKeepsTheVerdict()
    {
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains("Robin mag Oliven nicht", html, StringComparison.Ordinal);
        Assert.Contains("Im Rezept: 50 g schwarze Oliven", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Robin mag Koriander nicht", html, StringComparison.Ordinal);
        Assert.Contains("verdict-panel--warn", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_WithoutDislikes_HasNoTasteBox()
    {
        _ = _store.Save(Robin().Id, "Robin", IntoleranceSettings.Default, []);
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.DoesNotContain("taste-heading", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveProfile_StoresCleanedDislikes_AndThePageShowsThem()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var robin = Robin();
        // Two chips plus what is still typed in the field (pasted with commas).
        using var resp = await client.PostFormAsync($"/profile/person/{robin.Id}", "/profile/save",
        [
            new("id", robin.Id),
            new("name", "Robin"),
            new("histamine", "true"),
            new("dislikes", "Kapern"),
            new("dislikes", "kapern"),
            new("dislikes", " Rosenkohl,, kapern ; Fenchel "),
        ]);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(["Kapern", "Rosenkohl", "Fenchel"], Robin().Dislikes);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{robin.Id}", UriKind.Relative));
        Assert.Contains("name=\"dislikes\" value=\"Kapern\" checked", page, StringComparison.Ordinal);
        Assert.Contains("name=\"dislikes\" value=\"Fenchel\" checked", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveProfile_TakesALearnedTasteBack_AndBringsItBack()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var id = Robin().Id;

        await Post(new("learnedShown", "pilz"), new("learnedShown", "lachs"), new("learned", "lachs"));
        Assert.Equal(["pilz"], Robin().NotLearned);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{id}", UriKind.Relative));
        Assert.Matches("name=\"learned\" value=\"pilz\"(?! checked)", page);

        await Post();
        Assert.Equal(["pilz"], Robin().NotLearned);

        await Post(new("learnedShown", "pilz"), new("learned", "pilz"));
        Assert.Null(Robin().NotLearned);

        async Task Post(params KeyValuePair<string, string>[] learned)
        {
            using var resp = await client.PostFormAsync(
                $"/profile/person/{id}", "/profile/save", [new("id", id), new("name", "Robin"), new("histamine", "true"), new("dislikes", "Kapern"), .. learned]);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        }
    }

    [Fact]
    public void Store_KeepsEveryTasteTakenBack()
    {
        var robin = Robin();
        string[] many = [.. Enumerable.Range(1, 60).Select(i => $"zutat {i}")];

        Assert.Equal(many, _store.Save(robin.Id, robin.Name, robin.Settings, notLearned: many).NotLearned);
    }

    [Fact]
    public void Store_KeepsDislikes_WhenACallerDoesNotEditThem_AndReadsOlderFiles()
    {
        var robin = Robin();
        var renamed = _store.Save(robin.Id, "Robin B.", IntoleranceSettings.Default);
        Assert.Equal(["Oliven", "Koriander"], renamed.Dislikes);

        var path = Path.Combine(_dir, "old-profiles.json");
        File.WriteAllText(path, """[ { "id": "a", "name": "Alt", "settings": { "histamineActive": true, "lactoseActive": false, "assumeFresh": true } } ]""");
        Assert.Null(Assert.Single(new ProfileStore(path).GetAll()).Dislikes);
    }
}
