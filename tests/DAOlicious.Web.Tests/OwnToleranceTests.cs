using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Own tolerance per ingredient: saved with the person, used for the verdict and the "why?".</summary>
public sealed class OwnToleranceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-own-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public OwnToleranceTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new RecipeIngredientDto("300 g Spinat", "spinat", 300, "g", "Supporting")],
            Flags = [new FlaggedIngredientDto("Spinat", "Supporting", "Avoid", ["HighHistamineContent"], false, "None", null, CanonicalName: "spinat")],
        });
        _factory = new ProfileTestFactory(_query, _store);
    }

    private PersonProfile Standard() => _store.GetAll()[0];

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
    public async Task SaveProfile_StoresCleanedLists_AndThePageShowsThem()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];

        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("id", Standard().Id),
            new("name", "Standard"),
            new("histamine", "true"),
            // A ticked chip, plus a typed, unsplit rest in the same field.
            new("tolerated", "Tomate"),
            new("tolerated", " tomate ; Spinat "),
            new("notTolerated", "Knoblauch"),
            new("notTolerated", ""),
        ]);
        using var resp = await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(["Tomate", "Spinat"], Standard().Settings.Tolerated);
        Assert.Equal(["Knoblauch"], Standard().Settings.NotTolerated);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        // Each saved word comes back as a ticked chip of its own field.
        Assert.Contains("name=\"tolerated\" value=\"Tomate\" checked", page, StringComparison.Ordinal);
        Assert.Contains("name=\"tolerated\" value=\"Spinat\" checked", page, StringComparison.Ordinal);
        Assert.Contains("name=\"notTolerated\" value=\"Knoblauch\" checked", page, StringComparison.Ordinal);
        Assert.Contains("id=\"tolerated-input\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_TurnsGreen_WhenThePersonToleratesIt()
    {
        _ = _store.Save(Standard().Id, "Standard", IntoleranceSettings.Default with { Tolerated = ["Spinat"] });
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains("verdict-panel--ok", html, StringComparison.Ordinal);
        // The reason stays: the spinach is named, and green does not claim "according to the list".
        Assert.Contains("why__item--ok", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Spinat</strong>", html, StringComparison.Ordinal);
        Assert.Contains("Passt nach eigener Erfahrung", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Passt laut Liste", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_SaysWhy_WhenThePersonDoesNotTolerateIt()
    {
        _ = _store.Save(Standard().Id, "Standard", IntoleranceSettings.Default with { NotTolerated = ["Spinat"] });
        using var client = _factory.CreateClient();
        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains("ach eigener Erfahrung unvertr", html, StringComparison.Ordinal);
    }
}
