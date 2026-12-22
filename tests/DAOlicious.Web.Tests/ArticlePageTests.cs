using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Knowledge articles in the app (ADR 0041): article page, help list and the "Mehr dazu" line.</summary>
public sealed class ArticlePageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-articles-" + Guid.NewGuid().ToString("N"));
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public ArticlePageTests()
    {
        var query = new FakeRecipeQuery();
        query.Setup(TestData.ValidId, TestData.MakeDetail(TestData.ValidId, Verdict.Yellow, ["Tomate"]));
        query.Setup("gruen", TestData.MakeDetail("gruen", Verdict.Green));
        _factory = new ProfileTestFactory(query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task ArticlePage_ShowsText_Disclaimer_Sources_AndTheWayBack()
    {
        var html = await Get("/knowledge/dao?returnUrl=%2Frecipe%2Fx");

        Assert.Contains("<h1 class=\"page-title\">Was ist DAO?</h1>", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Setzt Histamin frei:</strong>", html, StringComparison.Ordinal);
        Assert.Contains("Kein medizinisches Versprechen", html, StringComparison.Ordinal);
        Assert.Contains("https://doi.org/10.1007/s40629-017-0011-5", html, StringComparison.Ordinal);
        Assert.Contains("Stand: Dezember 2026", html, StringComparison.Ordinal);
        Assert.Contains("class=\"back-link\" href=\"/recipe/x\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ArticlePage_IgnoresAForeignReturnUrl()
    {
        var html = await Get("/knowledge/dao?returnUrl=https%3A%2F%2Fevil.example");

        Assert.Contains("class=\"back-link\" href=\"/\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("evil.example", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownArticle_SaysNotFound()
    {
        var html = await Get("/knowledge/gibt-es-nicht");

        Assert.Contains("Diese Seite gibt es nicht", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Help_ListsEveryArticle_RatingFirst()
    {
        var html = await Get("/help");

        var section = html.IndexOf("id=\"wissen\"", StringComparison.Ordinal);
        Assert.True(section > html.IndexOf("id=\"rundgaenge\"", StringComparison.Ordinal));
        Assert.True(section < html.IndexOf("id=\"fragen\"", StringComparison.Ordinal));
        var rating = html.IndexOf("href=\"/knowledge/rating?returnUrl=%2Fhelp%23wissen\"", StringComparison.Ordinal);
        Assert.True(rating > section);
        Assert.True(rating < html.IndexOf("href=\"/knowledge/dao?", StringComparison.Ordinal));
        Assert.DoesNotContain("1 Min. Lesezeit", html, StringComparison.Ordinal); // says nothing on every row
    }

    [Fact]
    public async Task RecipePanel_LinksTheArticleBehindTheReason_ButNotTheRatingTwice()
    {
        var html = await Get($"/recipe/{TestData.ValidId}");

        var more = html.IndexOf("verdict-panel__more\"", StringComparison.Ordinal);
        Assert.True(more >= 0);
        var line = html[more..html.IndexOf("</p>", more, StringComparison.Ordinal)];
        Assert.Contains($"href=\"/knowledge/histamine-in-food?returnUrl=%2Frecipe%2F{TestData.ValidId}\"", line, StringComparison.Ordinal);
        Assert.Contains("Histamin im Essen", line, StringComparison.Ordinal);
        Assert.DoesNotContain("/knowledge/rating", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GreenRecipe_WithoutReasons_HasNoMoreLine()
    {
        var html = await Get("/recipe/gruen");

        Assert.DoesNotContain("verdict-panel__more", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersonPage_LinksTheBackgroundOfTheirSettings_AfterTheForm()
    {
        var html = await Get($"/profile/person/{ProfileStore.DefaultId}");

        var line = Line(html, "person-form__articles");
        Assert.Contains("histamine-in-food?returnUrl=%2Fprofile%2Fperson%2Fstandard", line, StringComparison.Ordinal);
        Assert.Contains("/knowledge/lactose", line, StringComparison.Ordinal);
        // After the form: a tap on a link must never drop unsaved changes.
        Assert.True(html.IndexOf("person-form__articles", StringComparison.Ordinal) > html.IndexOf("</form>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task KitchenCard_LinksTheBackgroundOfTheParty()
    {
        var html = await Get("/eating-out");

        var line = Line(html, "eat__articles");
        Assert.Contains("/knowledge/histamine-in-food?returnUrl=%2Feating-out", line, StringComparison.Ordinal);
        Assert.Contains("/knowledge/lactose", line, StringComparison.Ordinal);
    }

    private static string Line(string html, string cssClass)
    {
        var start = html.IndexOf(cssClass + "\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"no {cssClass} line");
        return html[start..html.IndexOf("</p>", start, StringComparison.Ordinal)];
    }

    private Task<string> Get(string url) => _client.GetStringAsync(new Uri(url, UriKind.Relative));
}
