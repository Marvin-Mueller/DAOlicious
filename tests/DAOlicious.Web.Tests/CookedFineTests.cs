using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>"Cooked is fine" for pollen traits (ADR 0071): saved with the person, used for the verdict and named under "Why?".</summary>
public sealed class CookedFineTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-cooked-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public CookedFineTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new RecipeIngredientDto("3 Äpfel", "apfel", 3, "", "Defining")],
            Flags =
            [
                new FlaggedIngredientDto("Apfel", "Defining", "WellTolerated", [], false, "None", null,
                    Contains: ["BirchPollenFoods"], CanonicalName: "apfel", Heat: "heated", HeatLabile: ["BirchPollenFoods"]),
            ],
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

    private async Task<HttpStatusCode> Save(HttpClient client, params KeyValuePair<string, string>[] fields)
    {
        var html = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];
        using var form = new FormUrlEncodedContent(
            [new("__RequestVerificationToken", token), new("id", Standard().Id), new("name", "Standard"), .. fields]);
        using var resp = await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);
        return resp.StatusCode;
    }

    [Fact]
    public async Task SaveProfile_KeepsTheSwitch_OnlyForAnAvoidedPollenTrait()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        Assert.Equal(HttpStatusCode.Redirect, await Save(client,
            new("avoid", "BirchPollenFoods"), new("cookedFine-BirchPollenFoods", "true"), new("cookedFine-GrassPollenFoods", "true")));

        Assert.Equal(FoodTraits.BirchPollenFoods, Standard().Settings.CookedFine);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        Assert.Contains(
            "id=\"cookedFine-BirchPollenFoods\" name=\"cookedFine-BirchPollenFoods\" value=\"true\" checked", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_TurnsGreen_AndNamesTheCookedLine()
    {
        _ = _store.Save(Standard().Id, "Standard", new IntoleranceSettings(false, false, true)
        { Avoid = FoodTraits.BirchPollenFoods, CookedFine = FoodTraits.BirchPollenFoods });
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains("verdict-panel--ok", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Apfel</strong>", html, StringComparison.Ordinal);
        Assert.Contains("hier aber gekocht", html, StringComparison.Ordinal);
        Assert.Contains("Heikles nur gekocht oder gebacken", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/wissen/pollen", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_StaysFlagged_WithoutTheSwitch()
    {
        _ = _store.Save(Standard().Id, "Standard", new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.BirchPollenFoods });
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.DoesNotContain("verdict-panel--ok", html, StringComparison.Ordinal);
        Assert.DoesNotContain("hier aber gekocht", html, StringComparison.Ordinal);
    }
}
