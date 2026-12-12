using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Metric or US measures per device (ADR 0080): the choice in the language sheet, the cookie,
/// and the recipe page showing the stored metric amounts and oven temperatures converted.
/// </summary>
public sealed class MeasureSettingTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    public MeasureSettingTests()
    {
        _host.Setup(new RecipeDetail(
            "risotto", "Risotto", "https://example.org/risotto", Verdict.Green, false,
            [new("200 g Reis", "reis", 200, "g", "Defining"), new("1 l Brühe", "brühe", 1000, "ml", "Defining"), new("2 EL Öl", "öl", 2, "el", "Supporting")],
            [], ["Im Ofen bei 180 °C garen."]));
    }

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Choose_Us_SetsCookie_AndGoesBackToTheSheet()
    {
        var resp = await _host.Client.GetAsync(new Uri("/darstellung?masse=us&returnUrl=%2Fprofile%3Fblatt%3Dsprache", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/profile?blatt=sprache", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{MeasurePreference.CookieName}=us", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choose_Metric_DeletesCookie()
    {
        var resp = await _host.Client.GetAsync(new Uri("/darstellung?masse=metrisch", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("us", MeasureSystem.Us)]
    [InlineData("US", MeasureSystem.Us)]
    [InlineData("metrisch", MeasureSystem.Metric)]
    [InlineData(null, MeasureSystem.Metric)]
    [InlineData("imperial", MeasureSystem.Metric)]
    public void Parse_KnowsUsAndDefaultsToMetric(string? value, MeasureSystem expected) =>
        Assert.Equal(expected, MeasurePreference.Parse(value));

    [Fact]
    public async Task Settings_ShowLanguageAndMeasures_AndMarkTheChoice()
    {
        var html = await GetAsync("/profile", us: true);

        Assert.Contains("Automatisch · US", html, StringComparison.Ordinal);
        Assert.Contains("masse=us&amp;returnUrl=%2Fprofile%3Fblatt%3Dsprache\" class=\"segmented__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_InUs_ShowsUsAmountsAndFahrenheit()
    {
        var html = await GetAsync("/recipe/risotto", us: true);

        Assert.Contains(">7 oz<", html, StringComparison.Ordinal);
        Assert.Contains(">4 ¼ Cups<", html, StringComparison.Ordinal);
        Assert.Contains(">2 EL<", html, StringComparison.Ordinal); // spoons stay
        Assert.Contains("bei 350 °F garen", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_Metric_ShowsTheStoredAmounts()
    {
        var html = await GetAsync("/recipe/risotto", us: false);

        Assert.Contains(">200 g<", html, StringComparison.Ordinal);
        Assert.Contains("bei 180 °C garen", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData(null, false)]
    public async Task DraftPage_SaysWhenTheRecipeWasTranslated(string? from, bool shown)
    {
        var drafts = _host.Services.GetRequiredService<DraftStore>();
        var id = drafts.CreateBlank();
        var file = drafts.DraftFileOf(id);
        var json = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(file))!.AsObject();
        json["blank"] = false;
        json["translated_from"] = from;
        await File.WriteAllTextAsync(file, json.ToJsonString());

        var page = await _host.Client.GetStringAsync(new Uri($"/import/entwurf/{id}", UriKind.Relative));

        Assert.Equal(shown, page.Contains("Übersetzt und umgerechnet", StringComparison.Ordinal));
    }

    private async Task<string> GetAsync(string path, bool us)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, path);
        if (us)
        {
            req.Headers.Add("Cookie", $"{MeasurePreference.CookieName}=us");
        }

        return await (await _host.Client.SendAsync(req)).Content.ReadAsStringAsync();
    }
}
