using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The pure ranking of suggested markets per line (48c, docs/features/multi-market-trip.md).</summary>
public sealed class MarketSuggestionsTests
{
    private static readonly Market Migros = Shop("m", "Migros Limmatplatz", "migros");
    private static readonly Market Coop = Shop("c", "Coop City", "coop");
    private static readonly Market Dm = Shop("d", "dm Langstrasse", "dm");
    private static readonly DateTimeOffset At = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
    private static readonly Dictionary<string, ItemProduct> NoProducts = [];
    private static readonly Dictionary<string, IReadOnlyList<PaidPrice>> NoPrices = [];

    [Fact]
    public void One_market_on_the_trip_suggests_nothing()
    {
        var prices = Prices(("Reisnudeln", 3.00m, "Migros Limmatplatz"), ("Reisnudeln", 2.40m, "Coop City"));
        Assert.Empty(MarketSuggestions.For([Line("Reisnudeln")], [Migros], NoProducts, prices));
    }

    [Fact]
    public void The_usual_product_market_comes_first()
    {
        var products = new Dictionary<string, ItemProduct> { [ShoppingList.KeyOf("Milch")] = new("MILCH", "aha! Milch", "Coop City", At) };
        var prices = Prices(("Milch", 1.20m, "Migros Limmatplatz"), ("Milch", 1.90m, "Coop City"));

        var suggestion = Assert.Single(MarketSuggestions.For([Line("Milch")], [Migros, Coop], products, prices));

        Assert.Equal(Coop, suggestion.Market);
        Assert.Equal(MarketSuggestionReason.Usual, suggestion.Reason);
        Assert.Equal("aha! Milch", suggestion.Product);
    }

    [Fact]
    public void A_usual_product_bought_at_the_current_stop_is_not_moved_to_a_cheaper_market()
    {
        var products = new Dictionary<string, ItemProduct> { [ShoppingList.KeyOf("Milch")] = new("MILCH", "aha! Milch", "Migros Limmatplatz", At) };
        var prices = Prices(("Milch", 1.90m, "Migros Limmatplatz"), ("Milch", 1.20m, "Coop City"));

        Assert.Empty(MarketSuggestions.For([Line("Milch")], [Migros, Coop], products, prices));
    }

    [Fact]
    public void A_lower_price_elsewhere_on_the_trip_is_suggested_with_both_prices()
    {
        var prices = Prices(("Reisnudeln", 3.00m, "Migros Limmatplatz"), ("Reisnudeln", 2.40m, "Coop City"));

        var suggestion = Assert.Single(MarketSuggestions.For([Line("Reisnudeln")], [Migros, Coop], NoProducts, prices));

        Assert.Equal((Coop, MarketSuggestionReason.Cheaper), (suggestion.Market, suggestion.Reason));
        Assert.Equal(2.40m, suggestion.Price?.Amount);
        Assert.Equal(3.00m, suggestion.Instead?.Amount);
    }

    [Fact]
    public void No_price_at_the_current_stop_or_a_higher_one_elsewhere_suggests_nothing()
    {
        Assert.Empty(MarketSuggestions.For([Line("Reisnudeln")], [Migros, Coop], NoProducts, Prices(("Reisnudeln", 2.40m, "Coop City"))));
        Assert.Empty(MarketSuggestions.For([Line("Reisnudeln")], [Migros, Coop], NoProducts,
            Prices(("Reisnudeln", 2.00m, "Migros Limmatplatz"), ("Reisnudeln", 2.40m, "Coop City"))));
    }

    [Fact]
    public void Euro_and_franc_prices_are_never_compared()
    {
        var edeka = Shop("e", "Edeka Demo", "edeka");
        var rewe = Shop("r", "Rewe Demo", "rewe");
        var prices = Prices(("Reis", 3.00m, "Migros Limmatplatz"), ("Reis", 2.40m, "Edeka Demo"), ("Reis", 1.90m, "Rewe Demo"), ("Reis", 1.00m, "Coop City"));

        Assert.Empty(MarketSuggestions.For([Line("Reis")], [Migros, edeka], NoProducts, prices));
        // Coop's address says nothing about its country, so on a trip across the border it is left out too.
        var suggestion = Assert.Single(MarketSuggestions.For([Line("Reis")], [edeka, Migros, rewe, Coop], NoProducts, prices));
        Assert.Equal((rewe, 2.40m), (suggestion.Market, suggestion.Instead?.Amount));
    }

    [Fact]
    public void Prices_for_different_packs_are_not_compared()
    {
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>>
        {
            [ShoppingPriceStore.Key("Reis")] =
            [
                new("REIS", "Reis", 3.00m, "Migros Limmatplatz", At, new PackSize(1000, PackSize.Grams)),
                new("REIS", "Reis", 2.00m, "Coop City", At, new PackSize(500, PackSize.Grams)),
            ],
        };
        Assert.Empty(MarketSuggestions.For([Line("Reis")], [Migros, Coop], NoProducts, prices));
    }

    [Fact]
    public void Free_from_items_go_to_a_drugstore_on_the_trip()
    {
        var swap = Line("Laktosefreie Milch") with { Replaces = ["Milch"] };
        var named = Line("Laktosefreier Rahm");

        var suggestions = MarketSuggestions.For([swap, named, Line("Brot")], [Migros, Dm], NoProducts, NoPrices);

        Assert.Equal(["Laktosefreie Milch", "Laktosefreier Rahm"], suggestions.Select(s => s.Name));
        Assert.All(suggestions, s => Assert.Equal((Dm, MarketSuggestionReason.Kind), (s.Market, s.Reason)));
        Assert.Empty(MarketSuggestions.For([swap], [Dm, Migros], NoProducts, NoPrices)); // already bought at the drugstore
    }

    [Fact]
    public void A_substitute_without_a_free_from_name_gets_no_shop_kind_suggestion()
    {
        var oil = Line("Pflanzenöl (z. B. Rapsöl)") with { Replaces = ["Butter"] };

        Assert.Empty(MarketSuggestions.For([oil], [Migros, Dm], NoProducts, NoPrices));
    }

    [Fact]
    public void A_market_the_person_chose_on_the_trip_stays_and_lines_off_the_trip_get_one()
    {
        var prices = Prices(("Reisnudeln", 3.00m, "Migros Limmatplatz"), ("Reisnudeln", 2.40m, "Coop City"));
        Assert.Empty(MarketSuggestions.For([Line("Reisnudeln") with { MarketId = "m" }], [Migros, Coop], NoProducts, prices));

        var off = Assert.Single(MarketSuggestions.For([Line("Reisnudeln") with { MarketId = "gone" }], [Migros, Coop], NoProducts, prices));
        Assert.Equal(Coop, off.Market);
        Assert.Null(off.Instead);
    }

    [Theory]
    [InlineData("Laktosefreie Milch", true)]
    [InlineData("glutenfreies Brot", true)]
    [InlineData("Lactose-free yoghurt", true)]
    [InlineData("Leche sin lactosa", true)]
    [InlineData("Milch", false)]
    public void Free_from_names_are_recognised(string name, bool expected) =>
        Assert.Equal(expected, MarketSuggestions.IsFreeFrom(Line(name)));

    private static ShoppingLine Line(string name) =>
        new(ShoppingList.KeyOf(name), name, "", [], [], false, [], false);

    private static Market Shop(string id, string name, string chain) => new(id, chain, name, "", "", 0, 0, null);

    private static Dictionary<string, IReadOnlyList<PaidPrice>> Prices(params (string Name, decimal Amount, string Market)[] paid) =>
        paid.GroupBy(p => ShoppingPriceStore.Key(p.Name)).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<PaidPrice>)[.. g.Select(p => new PaidPrice(g.Key, p.Name, p.Amount, p.Market, At))]);
}
