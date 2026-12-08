using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>"Ich habe noch" on the recipe list (wish 28b, docs/features/leftovers.md): words, filter, order, URL.</summary>
public sealed class RecipeHaveFilterTests
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();

    private static readonly RecipeListItem[] Recipes =
    [
        new("pfanne", "Zucchinipfanne", "", Verdict.Yellow, false, [], CanonicalNames: ["zucchini", "reis", "hähnchen", "salz"]),
        new("risotto", "Risotto", "", Verdict.Green, false, [], CanonicalNames: ["reis", "zwiebel", "parmesan"]),
        new("pilaw", "Pilaw", "", Verdict.Green, false, [], CanonicalNames: ["basmatireis", "wasser"]),
        new("lachs", "Lachs", "", Verdict.Green, false, [], CanonicalNames: ["lachs", "dill"]),
        new("alt", "Altes Rezept", "", Verdict.Green, false, []),
    ];

    private static RecipeListView View(string query) =>
        RecipeListView.From(new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query)));

    [Theory]
    [InlineData("?habe=Reis&habe=Zucchini", true)]
    [InlineData("?habe=Reis&showRed=true", true)]
    [InlineData("?habe=Reis&zeit=30", false)]
    [InlineData("?habe=Reis&kategorie=suppe", false)]
    [InlineData("?habe=Reis&q=pfanne", false)]
    [InlineData("?zeit=30", false)]
    public void OnlyHaveFilters_OnlyWhenTheWordsAloneNarrowTheList(string query, bool expected) =>
        Assert.Equal(expected, View(query).OnlyHaveFilters);

    [Fact]
    public void Have_KeepsRecipesUsingAWord_MostUsedFirstThenFewestMissing()
    {
        var ids = View("?habe=Reis&habe=Zucchini").Apply(Recipes, NoExtras).Select(r => r.Id);

        // Zucchinipfanne uses both words although it is Yellow; Pilaw misses nothing, Risotto two.
        Assert.Equal(["pfanne", "pilaw", "risotto"], ids);
    }

    [Fact]
    public void Have_OtherSortStillApplies() =>
        Assert.Equal(["pilaw", "risotto", "pfanne"], View("?habe=Reis&sort=az").Apply(Recipes, NoExtras).Select(r => r.Id));

    [Fact]
    public void Have_NothingUsesTheWord_KeepsNothing() =>
        Assert.Empty(View("?habe=Spargel").Apply(Recipes, NoExtras));

    [Fact]
    public void Have_RowMatch_SaysWhatIsUsedAndMissing()
    {
        var match = View("?habe=Reis").AtHome(Recipes[1], null);

        Assert.Equal(["reis"], match.Covered);
        Assert.Equal(["zwiebel", "parmesan"], match.Missing);
    }

    [Fact]
    public void Have_RoundTripsThroughTheUrl_EachWordCountsAsFilter()
    {
        var view = View("?habe=Reis&habe=&habe=Zucchini,%20Dill");

        Assert.Equal(["Reis", "Zucchini", "Dill"], view.HaveWords);
        Assert.Equal(3, view.FilterCount);
        Assert.Equal("/?habe=Reis&habe=Zucchini&habe=Dill", view.Url());
        Assert.Equal(["Reis", "Dill"], view.WithoutHave("zucchini").HaveWords);
        Assert.False(view.WithoutFilters().HasHave);
    }

    [Fact]
    public void Have_CleansWords_DropsDuplicatesAndKeepsAtMostTen()
    {
        var many = string.Join('&', Enumerable.Range(1, 14).Select(i => $"habe=Wort{i}"));

        Assert.Equal(RecipeListView.MaxHaveWords, View("?" + many).HaveWords.Count);
        Assert.Equal(["Reis"], View("?habe=Reis&habe=reis&habe=%20").HaveWords);
        Assert.False(View("?habe=").HasHave);
    }

    [Fact]
    public void Have_WithoutWords_LeavesTheListAlone()
    {
        Assert.Equal(5, View("").Apply(Recipes, NoExtras).Count);
        Assert.False(View("").AtHome(Recipes[0], null).Counts);
    }

    [Fact]
    public void HaveSuggestions_AreTheListsNamesCapitalised_Once() =>
        Assert.Equal(["Basmatireis", "Dill", "Hähnchen", "Lachs", "Parmesan", "Reis", "Salz", "Wasser", "Zucchini", "Zwiebel"],
            RecipeListView.HaveSuggestions(Recipes));
}
