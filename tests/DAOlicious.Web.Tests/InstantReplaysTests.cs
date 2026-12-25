using System.Net;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Taps a device sends again from its outbox (docs/plans/instant.md 53c) run once.</summary>
public sealed class InstantReplaysTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    private async Task<HttpStatusCode> FavoriteAsync(string id, bool on, string recipe = "gratin")
    {
        using var resp = await PostAsync("/recipes/favorite", id, age: null, ("recipeId", recipe), ("favorite", on ? "true" : "false"));
        return resp.StatusCode;
    }

    private async Task<HttpResponseMessage> PostAsync(string url, string id, string? age, params (string Key, string Value)[] fields)
    {
        var token = await _host.TokenAsync("/recipe/gratin");
        using var form = new FormUrlEncodedContent(
            [new(PageForm.TokenField, token), .. fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value))]);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(url, UriKind.Relative)) { Content = form };
        request.Headers.Add(InstantResults.Header, "1");
        request.Headers.Add(InstantReplayMiddleware.IdHeader, id);
        if (age is not null)
        {
            request.Headers.Add(InstantReplayMiddleware.AgeHeader, age);
        }

        return await _host.Client.SendAsync(request);
    }

    [Fact]
    public async Task ATapSentAgain_Answers204_AndDoesNotUndoALaterChange()
    {
        Assert.Equal(HttpStatusCode.NoContent, await FavoriteAsync("tap-00000001", on: true));
        Assert.Equal(HttpStatusCode.NoContent, await FavoriteAsync("tap-00000002", on: false));

        Assert.Equal(HttpStatusCode.NoContent, await FavoriteAsync("tap-00000001", on: true));

        Assert.False(_host.Extras.Get("gratin").Favorite);
    }

    [Fact]
    public async Task ATapThatStoredNothing_MayRunAgain()
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await FavoriteAsync("tap-00000003", on: true, recipe: "gone"));

        Assert.Equal(HttpStatusCode.NoContent, await FavoriteAsync("tap-00000003", on: true));
        Assert.True(_host.Extras.Get("gratin").Favorite);
    }

    [Fact]
    public async Task AnIdThatIsNoDeviceId_IsIgnored_AndTheTapRuns()
    {
        _ = await FavoriteAsync("x", on: true);
        _ = await FavoriteAsync("x", on: false);

        Assert.False(_host.Extras.Get("gratin").Favorite);
    }

    [Fact]
    public async Task ATapThatWaited_KeepsTheDayItWasMade()
    {
        var before = TwoDaysAgo();
        using var resp = await PostAsync("/recipes/tolerated", "tap-00000004", age: "172800000", // two days
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("tolerated", "true"));

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        var on = Assert.Single(_host.Extras.Get("gratin").Tried ?? []).On;
        Assert.InRange(on, before, TwoDaysAgo());
    }

    /// <summary>The household's day, not the UTC one: around midnight the two differ.</summary>
    private DateOnly TwoDaysAgo() =>
        _host.Services.GetRequiredService<AudienceResolver>().LocalDate(DateTimeOffset.UtcNow.AddDays(-2));

    [Theory]
    [InlineData("/recipes/stars", "stars", "2")]
    [InlineData("/recipes/tolerated", "tolerated", "true")]
    public async Task ATapOlderThanTheStoredAnswer_IsRefused_SoThePageShowsTheNewerOne(string url, string field, string value)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        _ = _host.Extras.SetRating("gratin", ProfileStore.DefaultId, 5, today);
        _ = _host.Extras.SetTried("gratin", ProfileStore.DefaultId, tolerated: false, null, today);

        using var resp = await PostAsync(url, "tap-00000005", age: "172800000", // two days
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), (field, value));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
        var kept = _host.Extras.Get("gratin");
        Assert.Equal(5, Assert.Single(kept.Ratings ?? []).Stars);
        Assert.False(Assert.Single(kept.Tried ?? []).Tolerated);
    }

    [Fact]
    public void ATapStillRunning_IsNotStartedTwice()
    {
        var replays = new InstantReplays();

        Assert.Equal(InstantReplays.Claim.Run, replays.Begin("home", "tap"));
        Assert.Equal(InstantReplays.Claim.Running, replays.Begin("home", "tap"));
        Assert.Equal(InstantReplays.Claim.Run, replays.Begin("other", "tap")); // ids count per household

        replays.Finish("home", "tap", stored: true);
        Assert.Equal(InstantReplays.Claim.Stored, replays.Begin("home", "tap"));
    }

    [Fact]
    public void OnlyTheNewestIdsAreKept()
    {
        var replays = new InstantReplays();
        for (var i = 0; i <= InstantReplays.Kept; i++)
        {
            _ = replays.Begin("home", $"tap-{i}");
            replays.Finish("home", $"tap-{i}", stored: true);
        }

        Assert.Equal(InstantReplays.Claim.Run, replays.Begin("home", "tap-0"));
        Assert.Equal(InstantReplays.Claim.Stored, replays.Begin("home", "tap-1"));
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("-5", 0)]
    [InlineData("nonsense", 0)]
    [InlineData("60000", 60_000)]
    [InlineData("99999999999999", 30L * 24 * 60 * 60 * 1000)]
    public void TappedAt_ReadsTheAge_WithinLimits(string? age, long expectedMs)
    {
        var now = new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);
        var request = new DefaultHttpContext().Request;
        request.Headers[InstantReplayMiddleware.AgeHeader] = age;

        Assert.Equal(now.AddMilliseconds(-expectedMs), InstantReplayMiddleware.TappedAt(request, now));
    }
}
