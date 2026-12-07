using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>Diet filter of the recipe list: traits as written, older rows never count as fitting.</summary>
public sealed class RecipeDietFilterTests
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();

    private static readonly RecipeListItem[] Recipes =
    [
        new("huhn", "Hähnchen mit Reis", "", Verdict.Green, false, [], Traits: FoodTraits.Meat),
        new("lachs", "Lachs mit Dill", "", Verdict.Green, false, [], Traits: FoodTraits.Fish | FoodTraits.Milk),
        new("gratin", "Kartoffelgratin", "", Verdict.Yellow, false, [], Traits: FoodTraits.Milk),
        new("dal", "Linsen-Dal", "", Verdict.Green, false, [], Traits: FoodTraits.None),
        new("alt", "Altes Rezept", "", Verdict.Green, false, [], HasLegacyFlags: true),
    ];

    private static string[] Ids(string query) =>
        [.. RecipeListView.From(new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query)))
            .Apply(Recipes, NoExtras).Select(r => r.Id).Order(StringComparer.Ordinal)];

    [Theory]
    [InlineData("?ernaehrung=pescetarisch", new[] { "dal", "gratin", "lachs" })]
    [InlineData("?ernaehrung=vegetarisch", new[] { "dal", "gratin" })]
    [InlineData("?ernaehrung=vegan", new[] { "dal" })]
    [InlineData("?ernaehrung=unbekannt", new[] { "alt", "dal", "gratin", "huhn", "lachs" })]
    public void Diet_KeepsOnlyFittingRecipes(string query, string[] expected) =>
        Assert.Equal(expected, Ids(query));

    [Fact]
    public void Diet_RoundTripsThroughTheUrl_AndCountsAsFilter()
    {
        var view = new RecipeListView(Diet: Diet.Vegan);

        Assert.Equal("/?ernaehrung=vegan", view.Url());
        Assert.Equal(1, view.FilterCount);
        Assert.Null(view.WithoutFilters().Diet);
    }
}

/// <summary>The list page says why older recipes are missing from a diet filter.</summary>
public sealed class RecipeDietFilterPageTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task DietFilter_ExplainsMissingOlderRecipes()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/?ernaehrung=vegetarisch", UriKind.Relative));

        Assert.Contains("2 ältere Rezepte ohne Angaben zur Ernährung", page, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/recipe/gratin\"", page, StringComparison.Ordinal);
    }
}
