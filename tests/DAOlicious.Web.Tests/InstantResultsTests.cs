using System.Globalization;
using System.Net;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;

namespace DAOlicious.Web.Tests;

/// <summary>Instant actions (ADR 0089, js/instant.js): <c>204</c> for the script, the redirect for a plain post.</summary>
public sealed class InstantResultsTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    private async Task<HttpResponseMessage> PostAsync(string url, bool instant, params (string Key, string Value)[] fields)
    {
        var token = await _host.TokenAsync("/recipe/gratin");
        using var form = new FormUrlEncodedContent(
            [new("__RequestVerificationToken", token), .. fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value))]);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(url, UriKind.Relative)) { Content = form };
        if (instant)
        {
            request.Headers.Add(InstantResults.Header, "1");
        }

        return await _host.Client.SendAsync(request);
    }

    [Fact]
    public async Task Favorite_FromTheScript_Answers204_AndStores()
    {
        var resp = await PostAsync("/recipes/favorite", instant: true, ("recipeId", "gratin"), ("favorite", "true"));

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.True(_host.Extras.Get("gratin").Favorite);
    }

    [Fact]
    public async Task Stars_FromTheScript_Answers204_AndStores()
    {
        var resp = await PostAsync("/recipes/stars", instant: true, ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("stars", "5"));

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.Equal(5, Assert.Single(_host.Extras.Get("gratin").Ratings ?? []).Stars);
    }

    [Fact]
    public async Task Tolerated_FromTheScript_Answers204_AndStores()
    {
        var resp = await PostAsync("/recipes/tolerated", instant: true, ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("tolerated", "true"));

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.True(Assert.Single(_host.Extras.Get("gratin").Tried ?? []).Tolerated);
    }

    [Fact]
    public async Task Stars_ForAnUnknownPerson_Answer422_AndStoreNothing()
    {
        var resp = await PostAsync("/recipes/stars", instant: true, ("recipeId", "gratin"), ("personId", "nobody"), ("stars", "5"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
        Assert.Null(_host.Extras.Get("gratin").Ratings);
    }

    [Fact]
    public async Task Favorite_ForAGoneRecipe_Answers422()
    {
        var resp = await PostAsync("/recipes/favorite", instant: true, ("recipeId", "gone"), ("favorite", "true"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
    }

    [Fact]
    public async Task SubstituteWorked_ForASubstituteTheRecipeDoesNotOffer_Answers422()
    {
        var resp = await PostAsync("/recipes/substitute-worked", instant: true,
            ("recipeId", "gratin"), ("original", "Sahne"), ("substitute", "Mondstaub"), ("worked", "true"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
    }

    [Theory]
    [InlineData("0", HttpStatusCode.NoContent)]
    [InlineData("20", HttpStatusCode.NoContent)]
    [InlineData("21", HttpStatusCode.UnprocessableEntity)]
    [InlineData("-1", HttpStatusCode.UnprocessableEntity)]
    [InlineData("plus", HttpStatusCode.UnprocessableEntity)]
    public async Task Guests_FromTheScript_RememberTheCountItself(string count, HttpStatusCode expected)
    {
        var resp = await PostAsync("/for/guests", instant: true, ("guests", count), ("returnUrl", "/recipe/gratin"));

        Assert.Equal(expected, resp.StatusCode);
        var stored = resp.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.Any(c => c.StartsWith($"{AudienceResolver.GuestCookieName}={count};", StringComparison.Ordinal));
        Assert.Equal(expected == HttpStatusCode.NoContent, stored);
    }

    [Theory]
    [InlineData("/recipe/gratin#zutaten", "/recipe/gratin#zutaten")]
    [InlineData("//evil.example", "/")]
    public async Task Guests_PlainPost_GoesBackToTheIngredients(string returnUrl, string expected)
    {
        var resp = await PostAsync("/for/guests", instant: false, ("guests", "1"), ("returnUrl", returnUrl));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(expected, resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task NoComplaints_FromTheScript_Answers204_And422WhenNothingWasStored()
    {
        var today = DateTimeOffset.UtcNow.ToString(DiaryEndpoints.DayFormat, CultureInfo.InvariantCulture);

        var stored = await PostAsync("/diary/no-symptoms", instant: true, ("personId", ProfileStore.DefaultId), ("day", today));
        var broken = await PostAsync("/diary/no-symptoms", instant: true, ("personId", ProfileStore.DefaultId), ("day", "2026-13-40"));
        var stranger = await PostAsync("/diary/no-symptoms", instant: true, ("personId", "nobody"), ("day", today));

        Assert.Equal(HttpStatusCode.NoContent, stored.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, broken.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stranger.StatusCode);
    }

    [Fact]
    public async Task InstantAnswer_NamesTheStampBeforeAndAfter()
    {
        var page = await _host.Client.GetAsync(new Uri("/recipe/gratin", UriKind.Relative));
        var shown = Assert.Single(page.Headers.GetValues(DataStamp.Header));

        var resp = await PostAsync("/recipes/favorite", instant: true, ("recipeId", "gratin"), ("favorite", "true"));

        Assert.Equal(shown, Assert.Single(resp.Headers.GetValues(DataStamp.BeforeHeader)));
        Assert.True(resp.Headers.Contains(DataStamp.Header));
    }

    [Fact]
    public async Task PlainPost_KeepsItsRedirect()
    {
        var resp = await PostAsync("/recipes/favorite", instant: false, ("recipeId", "gratin"), ("favorite", "true"));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/recipe/gratin", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task InstantPost_WithoutAntiforgery_IsStillRejected()
    {
        using var form = new FormUrlEncodedContent([new("recipeId", "gratin"), new("favorite", "true")]);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/recipes/favorite", UriKind.Relative)) { Content = form };
        request.Headers.Add(InstantResults.Header, "1");

        var resp = await _host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.False(_host.Extras.Get("gratin").Favorite);
    }

    [Fact]
    public async Task RecipePage_DeclaresTheInstantStates()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));

        Assert.Contains("data-instant=\"pressed\"", page, StringComparison.Ordinal);
        Assert.Contains("data-instant-flip", page, StringComparison.Ordinal);
        Assert.Contains("data-instant=\"value\"", page, StringComparison.Ordinal);
        Assert.Contains("data-words-5=", page, StringComparison.Ordinal);
    }
}
