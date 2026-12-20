using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>
/// "Small amounts are fine" (ADR 0028): saved with the person, used for the verdict and named under "Why?".
/// Also the sibling per-trait switch "avoid traces too" (ADR 0032 item 6), saved the same way.
/// </summary>
public sealed class SmallAmountsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-small-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public SmallAmountsTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new RecipeIngredientDto("1 TL Honig", "honig", 1, "tl", "Defining")],
            Flags =
            [
                new FlaggedIngredientDto("Honig", "Defining", "WellTolerated", [], false, "None", null,
                    Contains: ["Fructose", "Honey"], CanonicalName: "honig",
                    Doses: new Dictionary<string, string> { ["Fructose"] = "small" }),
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
        using var resp = await client.PostAsync(new Uri("/profile/save", UriKind.Relative), form);
        return resp.StatusCode;
    }

    [Fact]
    public async Task SaveProfile_KeepsTheSwitch_OnlyForAnAvoidedTrait()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        Assert.Equal(HttpStatusCode.Redirect, await Save(client,
            new("avoid", "Fructose"), new("smallFine-Fructose", "true"), new("smallFine-Sorbitol", "true")));

        Assert.Equal(FoodTraits.Fructose, Standard().Settings.SmallAmountsFine);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        Assert.Contains("id=\"smallFine-Fructose\" name=\"smallFine-Fructose\" value=\"true\" checked", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveProfile_KeepsTracesToo_OnlyForAnAvoidedTrait()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        Assert.Equal(HttpStatusCode.Redirect, await Save(client,
            new("avoid", "TreeNuts"), new("tracesToo-TreeNuts", "true"), new("tracesToo-Peanut", "true")));

        Assert.Equal(FoodTraits.TreeNuts, Standard().Settings.TracesToo);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        Assert.Contains("id=\"tracesToo-TreeNuts\" name=\"tracesToo-TreeNuts\" value=\"true\" checked", page, StringComparison.Ordinal);
        Assert.Contains("id=\"tracesToo-Peanut\" name=\"tracesToo-Peanut\" value=\"true\" />", page, StringComparison.Ordinal);
    }

    [Fact]
    public void GuestSettings_KeepTracesToo_OnlyForAnAvoidedTrait()
    {
        var form = new FormCollection(new Dictionary<string, StringValues>
        {
            ["avoid"] = new(["Peanut", "Milk"]),
            ["tracesToo-Peanut"] = "true",
            ["tracesToo-Sesame"] = "true",
        });

        var settings = ProfileEndpoints.GuestSettings(form);

        Assert.Equal(FoodTraits.Peanut, settings.TracesToo);
        Assert.Equal(FoodTraits.None, ProfileEndpoints.GuestSettings(new FormCollection(null)).TracesToo);
    }

    [Fact]
    public async Task SaveProfile_KeepsTheFructanSwitch_WithLowFodmap()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        Assert.Equal(HttpStatusCode.Redirect, await Save(client,
            new("avoid", "Fructans"), new("avoid", "Gluten"), new("smallFine-Fructans", "true"), new("smallFine-Fructose", "true")));

        Assert.Equal(FoodTraits.Fructans, Standard().Settings.SmallAmountsFine);
        var page = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        Assert.Contains("id=\"smallFine-Fructans\" name=\"smallFine-Fructans\" value=\"true\" checked", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_TurnsGreen_AndNamesTheSmallAmount()
    {
        _ = _store.Save(Standard().Id, "Standard",
            new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Fructose, SmallAmountsFine = FoodTraits.Fructose });
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains("verdict-panel--ok", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Honig</strong>", html, StringComparison.Ordinal);
        Assert.Contains("pro Portion aber nur wenig", html, StringComparison.Ordinal);
        Assert.Contains("Heikles nur in kleiner Menge", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_StaysRed_WithoutTheSwitch()
    {
        _ = _store.Save(Standard().Id, "Standard", new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Fructose });
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.DoesNotContain("verdict-panel--ok", html, StringComparison.Ordinal);
        Assert.DoesNotContain("pro Portion aber nur wenig", html, StringComparison.Ordinal);
    }
}
