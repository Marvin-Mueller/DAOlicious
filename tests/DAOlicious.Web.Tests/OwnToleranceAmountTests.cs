using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>"Tolerated up to X g" (docs/features/personal-thresholds.md): kept on the person page, used for the verdict and the "why?".</summary>
public sealed class OwnToleranceAmountTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-upto-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _store;
    private readonly ProfileTestFactory _factory;

    public OwnToleranceAmountTests()
    {
        _store = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _factory = new ProfileTestFactory(_query, _store);
    }

    private PersonProfile Standard() => _store.GetAll()[0];

    private void Spinach(decimal? grams) =>
        _query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow) with
        {
            Ingredients = [new RecipeIngredientDto("300 g Spinat", "spinat", 300, "g", "Supporting")],
            Flags = [new FlaggedIngredientDto("Spinat", "Supporting", "Avoid", ["HighHistamineContent"], false, "None", null, CanonicalName: "spinat", Grams: grams)],
        });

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
    public async Task RecipePage_IsGreenUpToTheAmount_AndSaysSo()
    {
        Spinach(8m);
        _ = _store.Save(Standard().Id, "Standard", ToleratedAmounts.Add(IntoleranceSettings.Default, "Spinat", 10));
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.Contains("verdict-panel--ok", html, StringComparison.Ordinal);
        Assert.Contains("bis 10 g pro Portion nach eigener Erfahrung verträglich", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(75.0)]
    [InlineData(null)]
    public async Task RecipePage_WithMoreOrAnUnknownAmount_StillCounts(double? grams)
    {
        Spinach((decimal?)grams);
        _ = _store.Save(Standard().Id, "Standard", ToleratedAmounts.Add(IntoleranceSettings.Default, "Spinat", 10));
        using var client = _factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));

        Assert.DoesNotContain("verdict-panel--ok", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersonPage_ShowsTheAmountOnTheChip_AndSavingKeepsItOnlyForTickedWords()
    {
        Spinach(8m);
        var settings = ToleratedAmounts.Add(ToleratedAmounts.Add(IntoleranceSettings.Default, "Spinat", 10), "Tomate", 20);
        _ = _store.Save(Standard().Id, "Standard", settings);
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await client.GetStringAsync(new Uri($"/profile/person/{Standard().Id}", UriKind.Relative));
        Assert.Contains("Spinat · bis 10 g", html, StringComparison.Ordinal);
        // The stepper under the chips carries the amount (tolerated-amount-edit).
        Assert.Contains("name=\"upToWord\" value=\"Spinat\"", html, StringComparison.Ordinal);
        Assert.Matches("name=\"upToGrams\"[^>]*value=\"10\"", html);
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];

        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("id", Standard().Id),
            new("name", "Standard"),
            new("histamine", "true"),
            // Tomate was unticked; its amount is still posted and must go.
            new("tolerated", "Spinat"),
            new("toleratedUpTo", "10:Spinat"),
            new("toleratedUpTo", "20:Tomate"),
            new("toleratedUpTo", "x:Reis"),
        ]);
        using var resp = await client.PostAsync(new Uri("/profile/save", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(["Spinat"], Standard().Settings.Tolerated);
        Assert.Equal(new Dictionary<string, int> { ["Spinat"] = 10 }, Standard().Settings.ToleratedUpTo);
    }

    [Fact]
    public void Amounts_SurviveTheProfileFile()
    {
        _ = _store.Save(Standard().Id, "Standard", ToleratedAmounts.Add(IntoleranceSettings.Default, "Spinat", 10));

        var reloaded = new ProfileStore(Path.Combine(_dir, "profiles.json")).GetAll()[0].Settings;

        Assert.Equal(10, reloaded.UpTo("Spinat"));
        Assert.True(reloaded.Tolerates("spinat", 9m));
    }

    [Fact]
    public async Task RecipePage_WhyLabel_ShowsOnlyThePeopleEatingAlong()
    {
        // Robin rates spinach differently, but only the standard person eats today: the
        // "Warum?" label must not name anyone outside "Today for" (it once listed everyone saved).
        Spinach(8m);
        _ = _store.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));
        request.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={Standard().Id}");

        using var response = await client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("verdict-panel--warn", html, StringComparison.Ordinal);
        Assert.Equal(1, PeopleRows(html));
    }

    [Fact]
    public async Task RecipePage_WhyLabel_HasARowForEveryoneEatingAlong()
    {
        Spinach(8m);
        var robin = _store.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/recipe/{TestData.ValidId}", UriKind.Relative));
        request.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={Standard().Id},{robin.Id}");

        var html = await (await client.SendAsync(request)).Content.ReadAsStringAsync();

        Assert.Equal(2, PeopleRows(html));
        Assert.Contains("</span>Robin</span>", html, StringComparison.Ordinal);
    }

    private static int PeopleRows(string html) =>
        html.Split("class=\"fact-label__who\"", StringSplitOptions.None).Length - 1;
}
