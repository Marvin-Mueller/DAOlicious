using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The recipe list and its sheets in the native app: the web's filters over recipes rated on the device.</summary>
public sealed class DeviceRecipeListTests
{
    private static readonly PersonProfile Robin = new("p1", "Robin", IntoleranceSettings.Default, ["Pilze"]);

    private static readonly RecipeListItem[] Rated =
    [
        new("1", "Pilzrisotto", "", Verdict.Green, false, [], TotalTimeMinutes: 45, Tags: ["hauptgericht"], CanonicalNames: ["pilze"]),
        new("2", "Suppe", "", Verdict.Yellow, false, [], TotalTimeMinutes: 25, Tags: ["suppe"], CanonicalNames: ["kürbis"]),
        new("3", "Shakshuka", "", Verdict.Red, true, [], TotalTimeMinutes: 20, Tags: ["fruehstueck"], CanonicalNames: ["tomate"]),
    ];

    private readonly DeviceRecipeList _list = new(Rated, [Robin], month: 5);

    [Fact]
    public void WhatDoesNotFit_IsHiddenUntilAskedFor()
    {
        Assert.Equal(["1", "2"], _list.Shown(new()).Select(r => r.Id));
        Assert.Equal(["3", "2", "1"], _list.Shown(new(ShowRed: true, Sort: RecipeSort.Time)).Select(r => r.Id));
        Assert.Equal(["suppe", "hauptgericht"], _list.Categories(new()));
    }

    [Fact]
    public void EveryChoiceCountsWhatItLeaves()
    {
        var counts = _list.Counts(new());

        Assert.Equal(2, counts.Total);
        Assert.Equal(1, counts.For("time", "30"));
        Assert.Equal(1, counts.For("liked", "1"));
        Assert.Equal(3, _list.Counts(new(ShowRed: true)).Total);
    }

    [Fact]
    public void OnlyWhatTheDeviceCanAnswer_IsOffered()
    {
        Assert.True(_list.OffersTastes);
        Assert.False(new DeviceRecipeList(Rated, [Robin], month: 5, UiLanguage.English.Content).OffersTastes);
        Assert.False(_list.OffersSeason(new()));
        Assert.True(_list.OffersSeason(new(OnlyInSeason: true)));
    }

    [Fact]
    public void FavouritesAndNotes_CountAsOnTheWeb()
    {
        var list = new DeviceRecipeList(Rated, [Robin], month: 5, kept: new Dictionary<string, AppRecipeExtras>
        {
            ["2"] = new(Favorite: true, Servings: null, Note: "Mit Estragon"),
        });

        Assert.Equal(["2"], list.Shown(new(OnlyFavorites: true)).Select(r => r.Id));
        Assert.Equal(1, list.Counts(new()).For("favorites", "1"));
        Assert.Equal(["2"], list.Shown(new(Query: "Estragon")).Select(r => r.Id));
    }

    /// <summary>The sheets get the list's view in their address and hand it back the same way.</summary>
    [Fact]
    public void AView_TravelsThroughASheetsAddress()
    {
        var view = new RecipeListView(
            Query: "Käse & Brot", ShowRed: true, MaxMinutes: 30, Sort: RecipeSort.Newest, Category: "suppe", Diet: Diet.Vegan, Have: ["Reis", "Zimt, gemahlen"]);

        var address = view.Url(AppRoutes.Filter);

        Assert.StartsWith("/filter?q=K%C3%A4se%20%26%20Brot&", address, StringComparison.Ordinal);
        var back = RecipeListView.FromAddress(address);
        Assert.Equal(["Reis", "Zimt", "gemahlen"], back.HaveWords);
        Assert.Equal(view with { Have = null }, back with { Have = null });
        Assert.Equal(new RecipeListView(), RecipeListView.FromAddress(AppRoutes.Sort));
        Assert.Equal("/recipes", new RecipeListView().Url());
    }
}
