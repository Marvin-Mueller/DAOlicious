using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>How people of a split show on the list (wishes 42b and 42c, docs/features/shopping-together.md).</summary>
public sealed class TogetherNamesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly PersonProfile[] People =
        [new("tom", "Tom", IntoleranceSettings.Default), new("ana", "Ana", IntoleranceSettings.Default)];

    [Fact]
    public void Market_owners_name_who_goes_where_and_give_new_markets_to_the_first()
    {
        var split = new ShoppingTogether(Noon, [new("tom", [], ["m1"]), new("ana", [], ["m2"])], ByMarket: true);

        var owners = TogetherNames.MarketOwners(split, ["m1", "m2", "m3"], "tom", People, "Du");

        Assert.Equal("Du", owners["m1"]);
        Assert.Equal("Ana", owners["m2"]);
        Assert.Equal("Du", owners["m3"]); // added to the trip after the start
    }

    [Fact]
    public void Market_owners_are_empty_without_a_split_by_market()
    {
        var byDepartment = new ShoppingTogether(Noon, [new("tom", ["produce"]), new("ana", ["dairy"])]);

        Assert.Empty(TogetherNames.MarketOwners(null, ["m1"], "tom", People, "Du"));
        Assert.Empty(TogetherNames.MarketOwners(byDepartment, ["m1"], "tom", People, "Du"));
    }
}
