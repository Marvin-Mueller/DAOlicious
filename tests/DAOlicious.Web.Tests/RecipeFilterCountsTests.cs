using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Filter sheet counts: each choice counts what it would leave, everything else as it is.</summary>
public sealed class RecipeFilterCountsTests
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();

    private static readonly RecipeSeason July = new(SeasonMask.Of([6, 7, 8]), new Dictionary<int, int>());

    private static readonly RecipeListItem[] Recipes =
    [
        new("huhn", "Hähnchen mit Reis", "", Verdict.Green, false, [], TotalTimeMinutes: 35, Tags: ["hauptgericht"], Traits: FoodTraits.Meat),
        new("salat", "Zucchinisalat", "", Verdict.Green, false, [], TotalTimeMinutes: 15, Tags: ["salat"], Traits: FoodTraits.None, Season: July),
        new("gratin", "Kartoffelgratin", "", Verdict.Yellow, false, [], TotalTimeMinutes: 75, Tags: ["beilage"], Traits: FoodTraits.Milk),
        new("dal", "Linsen-Dal", "", Verdict.Green, false, [], TotalTimeMinutes: 40, Tags: ["hauptgericht"], Traits: FoodTraits.None, Season: July),
    ];

    private static readonly string[] Categories = ["hauptgericht", "salat", "beilage"];

    private static RecipeFilterCounts Counts(RecipeListView view) =>
        RecipeFilterCounts.Of(view, Recipes, Categories, NoExtras, people: null, month: 7, pantry: null);

    [Fact]
    public void Counts_EachChoice_WithTheOthersKept()
    {
        var counts = Counts(new RecipeListView(Diet: Diet.Vegetarian));

        Assert.Equal(3, counts.Total);
        Assert.Equal(4, counts.For("diet", ""));
        Assert.Equal(2, counts.For("diet", "vegan"));
        // Time keeps the diet: of the vegetarian three, one is ready in 30 minutes.
        Assert.Equal(1, counts.For("time", "30"));
        Assert.Equal(2, counts.For("time", "60"));
        Assert.Equal(1, counts.For("category", "hauptgericht"));
        Assert.Equal(0, counts.For("favorites", "1"));
        Assert.Equal(2, counts.For("season", "1"));
    }

    [Fact]
    public void Counts_ReplaceTheChoiceOfTheSameGroup()
    {
        var counts = Counts(new RecipeListView(MaxMinutes: 30));

        Assert.Equal(1, counts.Total);
        Assert.Equal(3, counts.For("time", "60"));
        Assert.Equal(4, counts.For("time", ""));
    }

    [Fact]
    public void Counts_FollowTheSearch()
    {
        var counts = Counts(new RecipeListView(Query: "zucchini"));

        Assert.Equal(1, counts.Total);
        Assert.Equal(1, counts.For("time", "30"));
        Assert.Equal(0, counts.For("category", "hauptgericht"));
    }

    [Fact]
    public void Count_MatchesApply()
    {
        var view = new RecipeListView(MaxMinutes: 60, Diet: Diet.Vegetarian, OnlyInSeason: true);

        Assert.Equal(view.Apply(Recipes, NoExtras, month: 7).Count, view.Count(Recipes, NoExtras, month: 7));
    }

    [Fact]
    public void UnknownChoice_HasNoCount() =>
        Assert.Null(Counts(new RecipeListView()).For("category", "dessert"));

    [Fact]
    public void SeasonSort_PutsInSeasonFirst_AndRoundTrips()
    {
        var view = new RecipeListView(Sort: RecipeSort.Season);

        Assert.Equal(["dal", "salat"], view.Apply(Recipes, NoExtras, month: 7).Take(2).Select(r => r.Id).Order(StringComparer.Ordinal));
        Assert.Equal("/recipes?sort=saison", view.Url());
        Assert.Equal(RecipeSort.Season, RecipeListView.From(new Microsoft.AspNetCore.Http.QueryCollection(
            Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(view.Url()[RecipeListView.Page.Length..]))).Sort);
    }
}

/// <summary>The count endpoint and the sheet as the page renders it.</summary>
public sealed class RecipeFilterCountPageTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Endpoint_CountsEveryChoice_ForTheFieldsSent()
    {
        using var json = System.Text.Json.JsonDocument.Parse(await _host.Client.GetStringAsync(
            new Uri(RecipeFilterCountEndpoints.Path + "?time=30", UriKind.Relative)));

        Assert.Equal(1, json.RootElement.GetProperty("total").GetInt32());
        var options = json.RootElement.GetProperty("options");
        Assert.Equal(2, options.GetProperty("time=").GetInt32());
        Assert.Equal(0, options.GetProperty("category=beilage").GetInt32());
        Assert.Equal(1, options.GetProperty("category=hauptgericht").GetInt32());
    }

    [Fact]
    public async Task Page_RendersCounts_AndTheButtonSaysHowMany()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipes?time=30", UriKind.Relative));

        Assert.Contains("data-count=\"time=\">2<", page, StringComparison.Ordinal);
        Assert.Contains("1 Rezept anzeigen", page, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"sort-sheet\"", page, StringComparison.Ordinal);
    }
}
