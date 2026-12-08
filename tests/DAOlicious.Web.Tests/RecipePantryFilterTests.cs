using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>"Cook with what I have" on the recipe list (wish 20d): filter, order, URL.</summary>
public sealed class RecipePantryFilterTests
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static readonly RecipeListItem[] Recipes =
    [
        new("risotto", "Risotto", "", Verdict.Green, false, [], CanonicalNames: ["Reis", "Zwiebel", "Parmesan", "Salz"]),
        new("pilaw", "Pilaw", "", Verdict.Green, false, [], CanonicalNames: ["Reis", "Zwiebel", "Wasser"]),
        new("curry", "Curry", "", Verdict.Yellow, false, [], CanonicalNames: ["Reis", "Kokosmilch"]),
        new("lachs", "Lachs", "", Verdict.Green, false, [], CanonicalNames: ["Lachs", "Dill"]),
        new("alt", "Altes Rezept", "", Verdict.Green, false, []),
    ];

    private static readonly PantryItem[] Pantry =
        [.. new[] { "Reis", "Zwiebeln" }.Select(n => new PantryItem(ShoppingList.KeyOf(n), n, [], "other", Monday))];

    private static RecipeListView View(string query) =>
        RecipeListView.From(new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query)));

    [Fact]
    public void FromPantry_KeepsRecipesWithSomethingAtHome_TrafficLightFirstThenFewestMissing()
    {
        var ids = View("?zuhause=1").Apply(Recipes, NoExtras, pantry: Pantry).Select(r => r.Id);

        Assert.Equal(["pilaw", "risotto", "curry"], ids);
    }

    [Fact]
    public void FromPantry_WithEmptyPantry_KeepsNothing() =>
        Assert.Empty(View("?zuhause=1").Apply(Recipes, NoExtras, pantry: []));

    [Fact]
    public void WithoutFilter_PantryChangesNothing()
    {
        var view = View("");

        Assert.Equal(5, view.Apply(Recipes, NoExtras, pantry: Pantry).Count);
        Assert.False(view.AtHome(Recipes[0], Pantry).Counts);
    }

    [Fact]
    public void AtHome_ListsWhatIsMissing()
    {
        var match = new RecipeListView(FromPantry: true).AtHome(Recipes[0], Pantry);

        Assert.Equal(["Parmesan"], match.Missing);
        Assert.True(match.Almost);
    }

    [Fact]
    public void FromPantry_RoundTripsThroughTheUrl_AndCountsAsFilter()
    {
        var view = new RecipeListView(FromPantry: true);

        Assert.Equal("/?zuhause=1", view.Url());
        Assert.Equal(1, view.FilterCount);
        Assert.False(view.WithoutFilters().FromPantry);
        Assert.True(View("?zuhause=1").FromPantry);
    }
}
