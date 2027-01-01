using DAOlicious.Domain;
using System.Net;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Tolerated it?" per person: stored with the extras, one answer per person.</summary>
public sealed class RecipeTriedStoreTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 7);
    private readonly TestDataDir _dir = new("dao-tried-");

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void LatestAnswerPerPersonWins_AndSurvivesReload()
    {
        var path = Path.Combine(_dir, RecipeExtrasStore.FileName);
        var store = new RecipeExtrasStore(path);

        _ = store.SetTried("gratin", "a", tolerated: true, "  halbe Portion\r\nging gut ", Day);
        _ = store.SetTried("gratin", "b", tolerated: true, null, Day);
        _ = store.SetTried("gratin", "b", tolerated: false, "", Day.AddDays(1));

        var tried = new RecipeExtrasStore(path).Get("gratin").Tried;
        Assert.NotNull(tried);
        Assert.Equal(
            [new TriedEntry("a", true, Day, "halbe Portion ging gut"), new TriedEntry("b", false, Day.AddDays(1), First: Day)],
            tried);
    }

    [Fact]
    public void AnAnswerFromAnEarlierDay_DoesNotReplaceANewerOne()
    {
        var path = Path.Combine(_dir, RecipeExtrasStore.FileName);
        var store = new RecipeExtrasStore(path);
        _ = store.SetTried("gratin", "a", tolerated: false, "Kopfweh", Day);

        Assert.False(store.SetTried("gratin", "a", tolerated: true, null, Day.AddDays(-1)));

        Assert.Equal([new TriedEntry("a", false, Day, "Kopfweh")], new RecipeExtrasStore(path).Get("gratin").Tried);
    }

    [Fact]
    public void RemovingTheLastAnswer_DropsTheEmptyEntry()
    {
        var path = Path.Combine(_dir, RecipeExtrasStore.FileName);
        var store = new RecipeExtrasStore(path);
        _ = store.SetTried("gratin", "a", tolerated: false, null, Day);

        store.RemoveTried("gratin", "a");

        Assert.Empty(new RecipeExtrasStore(path).GetAll());
    }

    [Fact]
    public void Open_IsTodaysPartyWithoutBothAnswers_InPartyOrder()
    {
        var kim = new PersonProfile("kim", "Kim", IntoleranceSettings.Default);
        var robin = new PersonProfile("robin", "Robin", IntoleranceSettings.Default);
        var alex = new PersonProfile("alex", "Alex", IntoleranceSettings.Default);
        TriedEntry[] tried = [new("robin", false, Day), new("alex", true, Day), new("other", true, Day)];
        RatingEntry[] ratings = [new("robin", 2, Day), new("kim", 5, Day)];

        // Kim rated but did not answer, Alex answered but did not rate, Robin did both.
        Assert.Equal([kim, alex], TriedOpen.For(tried, [kim, robin, alex], ratings));
        Assert.Equal([kim], TriedOpen.For(null, [kim], null));
        Assert.Equal([robin], TriedOpen.For(tried, [robin], null));
        Assert.Empty(TriedOpen.For(tried, [robin], ratings));
        Assert.Empty(TriedOpen.For(tried, [], ratings));
    }

    [Fact]
    public void Note_IsCutToTheLimit() =>
        Assert.Equal(TriedEntry.MaxNoteLength, TriedEntry.CleanNote(new string('x', TriedEntry.MaxNoteLength + 50))!.Length);
}

/// <summary>"Tolerated it?" on the recipe page and its form post.</summary>
public sealed class RecipeTriedEndpointTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task RecipePage_AsksTodaysPeople()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));

        Assert.Contains("id=\"vertragen\"", page, StringComparison.Ordinal);
        Assert.Contains("action=\"/recipes/tolerated\"", page, StringComparison.Ordinal);
        Assert.Contains($"name=\"personId\" value=\"{ProfileStore.DefaultId}\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_StoresTheAnswer_ShowsIt_AndDeleteRemovesIt()
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        var resp = await _host.PostAsync("/recipes/tolerated", token,
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("tolerated", "false"), ("note", "Bauchweh"));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/recipe/gratin#vertragen", resp.Headers.Location?.OriginalString);
        var entry = Assert.Single(_host.Extras.Get("gratin").Tried ?? []);
        Assert.Equal((ProfileStore.DefaultId, false, "Bauchweh"), (entry.PersonId, entry.Tolerated, entry.Note));
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));
        Assert.Contains("tried__state--no", page, StringComparison.Ordinal);
        Assert.Contains("Bauchweh", page, StringComparison.Ordinal);

        _ = await _host.PostAsync("/recipes/tolerated", token,
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("delete", "true"));
        Assert.Null(_host.Extras.Get("gratin").Tried);
    }

    [Fact]
    public async Task CookingMode_AsksWhoHasNotAnswered_UntilEveryoneDidBoth()
    {
        var cook = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/cook", UriKind.Relative));

        Assert.Contains("id=\"cook-finish\"", cook, StringComparison.Ordinal);
        Assert.Contains("name=\"notTolerated\"", cook, StringComparison.Ordinal);
        Assert.Contains($"name=\"person\" value=\"{ProfileStore.DefaultId}\"", cook, StringComparison.Ordinal);

        var token = await _host.TokenAsync("/recipe/gratin/cook");
        var resp = await _host.PostAsync("/recipes/tolerated", token,
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("tolerated", "true"));
        Assert.Equal("/recipe/gratin#vertragen", resp.Headers.Location?.OriginalString);

        // Still asked for the stars (docs/features/rating.md), then nobody is asked again.
        cook = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/cook", UriKind.Relative));
        Assert.Contains("id=\"cook-finish\"", cook, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"notTolerated\"", cook, StringComparison.Ordinal);
        Assert.Contains("name=\"notLiked\"", cook, StringComparison.Ordinal);
        _ = await _host.PostAsync("/recipes/stars", token,
            ("recipeId", "gratin"), ("personId", ProfileStore.DefaultId), ("stars", "3"));

        cook = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/cook", UriKind.Relative));
        Assert.DoesNotContain("cook-finish__ask", cook, StringComparison.Ordinal);
        Assert.Contains("name=\"left\"", cook, StringComparison.Ordinal); // what is left can be said every time
        Assert.Contains("data-cook=", cook, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unknown-person", "true")]
    [InlineData(ProfileStore.DefaultId, "maybe")]
    public async Task Post_UnknownPersonOrAnswer_StoresNothing(string personId, string tolerated)
    {
        var token = await _host.TokenAsync("/recipe/gratin");

        _ = await _host.PostAsync("/recipes/tolerated", token,
            ("recipeId", "gratin"), ("personId", personId), ("tolerated", tolerated));

        Assert.Null(_host.Extras.Get("gratin").Tried);
    }
}
