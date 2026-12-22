using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Stars per person (docs/features/rating.md): store, summary and the sort "most stars".</summary>
public sealed class RecipeRatingTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 8);
    private static readonly PersonProfile Kim = new("kim", "Kim", IntoleranceSettings.Default);
    private static readonly PersonProfile Robin = new("robin", "Robin", IntoleranceSettings.Default);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-stars-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private RecipeExtrasStore Store() => new(Path.Combine(_dir, RecipeExtrasStore.FileName));

    [Fact]
    public void SetRating_ReplacesPerPerson_MovesTheDate_AndSurvivesReload()
    {
        var store = Store();
        _ = store.SetRating("gratin", "kim", 3, Day);
        _ = store.SetRating("gratin", "robin", 5, Day);
        _ = store.SetRating("gratin", "kim", 4, Day.AddDays(1));

        var ratings = Store().Get("gratin").Ratings ?? [];
        Assert.Equal(2, ratings.Count);
        Assert.Contains(new RatingEntry("kim", 4, Day.AddDays(1)), ratings);
        Assert.Contains(new RatingEntry("robin", 5, Day), ratings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(6)]
    public void SetRating_NullOrOutOfRange_Clears(int? stars)
    {
        var store = Store();
        _ = store.SetRating("gratin", "kim", 4, Day);

        _ = store.SetRating("gratin", "kim", stars, Day);

        Assert.Empty(Store().GetAll());
    }

    [Fact]
    public void SetRating_TheSameStarsAgain_StayStored()
    {
        var store = Store();
        _ = store.SetRating("gratin", "kim", 4, Day);

        _ = store.SetRating("gratin", "kim", 4, Day);

        Assert.Equal([new RatingEntry("kim", 4, Day)], Store().Get("gratin").Ratings);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(null)]
    public void SetRating_ATapFromAnEarlierDay_DoesNotReplaceNewerStars(int? stars)
    {
        var store = Store();
        _ = store.SetRating("gratin", "kim", 5, Day);

        Assert.False(store.SetRating("gratin", "kim", stars, Day.AddDays(-1)));

        Assert.Equal([new RatingEntry("kim", 5, Day)], Store().Get("gratin").Ratings);
    }

    [Fact]
    public void Ratings_KeepTheEntry_WithoutAnyOtherExtra()
    {
        Assert.True(new RecipeExtras("gratin").IsEmpty);
        Assert.False(new RecipeExtras("gratin", Ratings: [new("kim", 1, Day)]).IsEmpty);
    }

    [Theory]
    [InlineData(1, CookAgain.RatherNot)]
    [InlineData(2, CookAgain.RatherNot)]
    [InlineData(3, CookAgain.SoSo)]
    [InlineData(4, CookAgain.Gladly)]
    [InlineData(5, CookAgain.Gladly)]
    public void Words_SayCookAgain(int stars, CookAgain meaning) => Assert.Equal(meaning, RatingEntry.Meaning(stars));

    [Fact]
    public void Summary_OnlyCountsTheParty_AndMissingStarsAreNotLiked()
    {
        RatingEntry[] ratings = [new("kim", 5, Day), new("other", 1, Day)];

        var one = RatingSummary.For(ratings, [Kim, Robin]);
        Assert.Equal((1, 5, 5.0, false), (one.Rated, one.Lowest, one.Mean, one.LikedByEveryone));
        Assert.Equal(1, one.Group);

        var both = RatingSummary.For([.. ratings, new("robin", 4, Day)], [Kim, Robin]);
        Assert.Equal((2, 4, 4.5, true), (both.Rated, both.Lowest, both.Mean, both.LikedByEveryone));
        Assert.Equal(0, both.Group);

        Assert.Equal(RatingSummary.None, RatingSummary.For(null, [Kim]));
        Assert.Equal(RatingSummary.None, RatingSummary.For(ratings, []));
        Assert.Equal(2, RatingSummary.None.Group);
    }

    [Fact]
    public void SortByStars_LikedByEveryoneFirst_ThenLowest_ThenMean_UnratedInDefaultOrder()
    {
        RecipeListItem[] recipes =
        [
            new("a", "Apfelkuchen", "", Verdict.Green, false, []),
            new("b", "Birnen", "", Verdict.Green, false, []),
            new("c", "Couscous", "", Verdict.Yellow, false, []),
            new("d", "Dal", "", Verdict.Green, false, []),
            new("e", "Eintopf", "", Verdict.Yellow, false, []),
            new("f", "Fenchel", "", Verdict.Green, false, []),
        ];
        var extras = new Dictionary<string, RecipeExtras>
        {
            // Only Kim, five stars: not "everyone".
            ["b"] = new("b", Ratings: [new("kim", 5, Day)]),
            // Both 4 or more: first.
            ["c"] = new("c", Ratings: [new("kim", 4, Day), new("robin", 5, Day)]),
            // Lowest 3, mean 4.
            ["d"] = new("d", Ratings: [new("kim", 3, Day), new("robin", 5, Day)]),
            // Lowest 3, mean 3.
            ["e"] = new("e", Ratings: [new("kim", 3, Day), new("robin", 3, Day)]),
        };

        var ids = new RecipeListView(Sort: RecipeSort.Stars).Apply(recipes, extras, [Kim, Robin]).Select(r => r.Id);

        Assert.Equal(["c", "b", "d", "e", "a", "f"], ids);
    }

    [Fact]
    public void SortByStars_RoundTripsInTheUrl()
    {
        var view = new RecipeListView(Sort: RecipeSort.Stars);
        Assert.Contains("sort=sterne", view.Url(), StringComparison.Ordinal);
        var back = RecipeListView.From(new Microsoft.AspNetCore.Http.QueryCollection(
            Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery("sort=sterne")));
        Assert.Equal(RecipeSort.Stars, back.Sort);
    }
}

/// <summary><c>POST /recipes/stars</c> and the star row on the recipe page.</summary>
public sealed class RecipeRatingEndpointTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Post_StoresTheStars_ShowsThem_AndTheSameStarClears()
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        var resp = await _host.PostAsync("/recipes/stars", token,
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("stars", "4"));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/recipe/gratin#vertragen", resp.Headers.Location?.OriginalString);
        Assert.Equal(4, Assert.Single(_host.Extras.Get("gratin").Ratings ?? []).Stars);
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));
        Assert.Contains("aria-pressed=\"true\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"stars\" value=\"0\"", page, StringComparison.Ordinal);

        _ = await _host.PostAsync("/recipes/stars", token,
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("stars", "0"));
        Assert.Null(_host.Extras.Get("gratin").Ratings);
    }

    [Theory]
    [InlineData("unknown-person", "3")]
    [InlineData(ProfileStore.DefaultId, "6")]
    [InlineData(ProfileStore.DefaultId, "-1")]
    [InlineData(ProfileStore.DefaultId, "viel")]
    public async Task Post_UnknownPersonOrStars_StoresNothing(string personId, string stars)
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        _ = await _host.PostAsync("/recipes/stars", token,
            ("recipeId", "gratin"), ("personId", personId), ("stars", stars));

        Assert.Null(_host.Extras.Get("gratin").Ratings);
    }

    [Fact]
    public async Task Post_WithoutAntiforgery_IsRejected()
    {
        using var content = new FormUrlEncodedContent([new("recipeId", "gratin"), new("personId", ProfileStore.DefaultId), new("stars", "4")]);
        var resp = await _host.Client.PostAsync(new Uri("/recipes/stars", UriKind.Relative), content);

        Assert.NotEqual(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Null(_host.Extras.Get("gratin").Ratings);
    }
}
