using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Tastes per person (ADR 0006): stored in the profile, shown as a note on the recipe page.</summary>
public sealed class TasteTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-tastes-" + Guid.NewGuid().ToString("N"));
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
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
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
        var html = await client.GetStringAsync(new Uri($"/profile/person/{robin.Id}", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];

        // Two chips plus what is still typed in the field (pasted with commas).
        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("id", robin.Id),
            new("name", "Robin"),
            new("histamine", "true"),
            new("dislikes", "Kapern"),
            new("dislikes", "kapern"),
            new("dislikes", " Rosenkohl,, kapern ; Fenchel "),
        ]);
        using var resp = await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(["Kapern", "Rosenkohl", "Fenchel"], Robin().Dislikes);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{robin.Id}", UriKind.Relative));
        Assert.Contains("name=\"dislikes\" value=\"Kapern\" checked", page, StringComparison.Ordinal);
        Assert.Contains("name=\"dislikes\" value=\"Fenchel\" checked", page, StringComparison.Ordinal);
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
