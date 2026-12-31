using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>"Tolerated it?" answers on the recipe list: markers per person and the filter (pure).</summary>
public sealed class RecipeTriedListTests
{
    private static readonly DateOnly Day = new(2026, 12, 7);
    private static readonly PersonProfile Kim = new("kim", "Kim", IntoleranceSettings.Default);
    private static readonly PersonProfile Robin = new("robin", "Robin", IntoleranceSettings.Default);

    private static readonly RecipeListItem[] Recipes =
    [
        new("gratin", "Kartoffelgratin", "", Verdict.Yellow, false, []),
        new("pasta", "Pasta mit Zucchini", "", Verdict.Yellow, false, []),
        new("huhn", "Hähnchen mit Reis", "", Verdict.Green, false, []),
    ];

    private static RecipeExtras Answers(string id, params (string Person, bool Tolerated)[] answers) =>
        new(id, Tried: [.. answers.Select(a => new TriedEntry(a.Person, a.Tolerated, Day))]);

    private static readonly Dictionary<string, RecipeExtras> Extras = new()
    {
        ["gratin"] = Answers("gratin", ("kim", true), ("robin", true)),
        ["pasta"] = Answers("pasta", ("robin", false), ("kim", true)),
        ["huhn"] = Answers("huhn", ("kim", true)),
    };

    [Fact]
    public void Marks_FollowThePartyOrder_AndSkipPeopleWithoutAnswer()
    {
        Assert.Equal([new TriedMark(Kim, true), new TriedMark(Robin, false)], RecipeTriedList.Marks(Extras["pasta"], [Kim, Robin]));
        Assert.Equal([new TriedMark(Kim, true)], RecipeTriedList.Marks(Extras["huhn"], [Kim, Robin]));
    }

    [Fact]
    public void Marks_OnlyForThePartyChosenToday() =>
        Assert.Equal([new TriedMark(Robin, false)], RecipeTriedList.Marks(Extras["pasta"], [Robin]));

    [Fact]
    public void Marks_EmptyWithoutAnswersOrParty()
    {
        Assert.Empty(RecipeTriedList.Marks(null, [Kim]));
        Assert.Empty(RecipeTriedList.Marks(new RecipeExtras("x"), [Kim]));
        Assert.Empty(RecipeTriedList.Marks(Extras["gratin"], []));
    }

    [Fact]
    public void ByEveryone_NeedsAYesFromEachPerson()
    {
        Assert.True(RecipeTriedList.ByEveryone(Extras["gratin"], [Kim, Robin]));
        Assert.False(RecipeTriedList.ByEveryone(Extras["pasta"], [Kim, Robin]));
        // Robin has not tried it yet: not proven for the whole table.
        Assert.False(RecipeTriedList.ByEveryone(Extras["huhn"], [Kim, Robin]));
        Assert.True(RecipeTriedList.ByEveryone(Extras["huhn"], [Kim]));
        Assert.False(RecipeTriedList.ByEveryone(Extras["huhn"], []));
    }

    [Fact]
    public void AllGoodRightAfterCooking_IsNoProofYet()
    {
        var early = new RecipeExtras("huhn", Tried: [new TriedEntry("kim", true, Day, At: DateTimeOffset.UnixEpoch)]);

        Assert.Empty(RecipeTriedList.Marks(early, [Kim]));
        Assert.False(RecipeTriedList.ByEveryone(early, [Kim]));
    }

    [Fact]
    public void Filter_ReadsAndWritesTheUrl()
    {
        var view = RecipeListView.From(new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery("?tolerated=1")));

        Assert.True(view.OnlyTriedByAll);
        Assert.Equal(1, view.FilterCount);
        Assert.Equal("/recipes?tolerated=1", view.Url());
        Assert.False(view.WithoutFilters().OnlyTriedByAll);
    }

    [Fact]
    public void Filter_CombinesWithEveryoneLikesIt()
    {
        var view = RecipeListView.From(new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery("?liked=1&tolerated=1")));

        Assert.True(view.OnlyLiked);
        Assert.True(view.OnlyTriedByAll);
        Assert.Equal(2, view.FilterCount);
        Assert.Equal(view, RecipeListView.From(new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(view.Url()[RecipeListView.Page.Length..]))));
        Assert.Equal(["gratin"], view.Apply(Recipes, Extras, [Kim, Robin]).Select(r => r.Id));
    }

    [Fact]
    public void Filter_KeepsOnlyWhatEveryoneTolerated()
    {
        var view = new RecipeListView(OnlyTriedByAll: true);

        Assert.Equal(["gratin"], view.Apply(Recipes, Extras, [Kim, Robin]).Select(r => r.Id));
        Assert.Equal(["huhn", "gratin", "pasta"], view.Apply(Recipes, Extras, [Kim]).Select(r => r.Id));
        Assert.Empty(view.Apply(Recipes, Extras));
    }

    [Fact]
    public void AnyAnswer_OnlyCountsThePartysPeople()
    {
        Assert.True(RecipeTriedList.AnyAnswer(Recipes, Extras, [Robin]));
        Assert.False(RecipeTriedList.AnyAnswer(Recipes, Extras, [new PersonProfile("other", "Other", IntoleranceSettings.Default)]));
    }

    [Fact]
    public void AnyAnswer_IgnoresAnswersOnRecipesNoLongerInTheList()
    {
        // Robin answered only on "gratin" and "pasta"; once those are gone (trash, removed), the filter would find nothing.
        Assert.False(RecipeTriedList.AnyAnswer(Recipes.Where(r => r.Id == "huhn"), Extras, [Robin]));
        Assert.True(RecipeTriedList.AnyAnswer(Recipes.Where(r => r.Id == "huhn"), Extras, [Kim]));
    }
}

/// <summary>"Tolerated it?" markers and filter on the rendered recipe list.</summary>
public sealed class RecipeTriedListPageTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task WithoutAnswers_NoMarkersAndNoFilter()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipes", UriKind.Relative));

        Assert.DoesNotContain("row__tried", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"tolerated\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Answers_OfferTheFilter_ThatKeepsWhatWasTolerated()
    {
        _ = _host.Extras.SetTried("gratin", ProfileStore.DefaultId, tolerated: false, null, new DateOnly(2026, 12, 7));
        _ = _host.Extras.SetTried("pasta", ProfileStore.DefaultId, tolerated: true, null, new DateOnly(2026, 12, 7));

        var page = await _host.Client.GetStringAsync(new Uri("/recipes", UriKind.Relative));
        // Declutter: the answers wait on the recipe page, the card stays short.
        Assert.DoesNotContain("row__tried", page, StringComparison.Ordinal);
        Assert.Contains("name=\"tolerated\"", page, StringComparison.Ordinal);

        var filtered = await _host.Client.GetStringAsync(new Uri("/recipes?tolerated=1", UriKind.Relative));
        Assert.Contains("/recipe/pasta", filtered, StringComparison.Ordinal);
        Assert.DoesNotContain("/recipe/gratin", filtered, StringComparison.Ordinal);
    }
}
