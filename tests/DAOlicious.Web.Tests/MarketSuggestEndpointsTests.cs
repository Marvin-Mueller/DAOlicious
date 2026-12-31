using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Suggested market per line through the page and the form post (48c, docs/features/multi-market-trip.md).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task A_lower_last_price_is_suggested_and_taken_per_line_or_all()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        var prices = new ShoppingPriceStore(Path.Combine(_dir, ShoppingPriceStore.FileName));
        var at = _factory.Services.GetRequiredService<TimeProvider>().GetUtcNow(); // old prices are no basis for a suggestion
        _ = prices.Note([("Reisnudeln", "3.00"), ("Kokosmilch", "2.10")], "Migros Limmatplatz", at);
        _ = prices.Note([("Reisnudeln", "2.40"), ("Kokosmilch", "1.80")], "Coop City", at);
        _ = _list.AddOwn("Reisnudeln");
        _ = _list.AddOwn("Kokosmilch");
        _ = _list.AddOwn("Brot");

        Assert.DoesNotContain("class=\"shop-suggest\"", await PageAsync("/shopping"), StringComparison.Ordinal); // one market: nothing to choose

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/1", ["step"] = "add" });
        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "way/2", ["step"] = "add" });
        var html = await PageAsync("/shopping");
        Assert.Contains("2 Vorschläge für deine Runde", html, StringComparison.Ordinal);
        Assert.Contains("Reisnudeln bei Coop City", html, StringComparison.Ordinal);
        Assert.Matches("2[.,]40 statt 3[.,]00", html);

        _ = await PostAsync(ShoppingMarketEndpoints.SuggestPath, new() { ["key"] = ShoppingList.KeyOf("Reisnudeln") });
        Assert.Equal("way/2", Line("Reisnudeln").MarketId);
        Assert.Null(Line("Kokosmilch").MarketId);

        _ = await PostAsync(ShoppingMarketEndpoints.SuggestPath, new() { ["all"] = "1" });
        Assert.Equal("way/2", Line("Kokosmilch").MarketId);
        Assert.Null(Line("Brot").MarketId); // no data, no suggestion
        Assert.DoesNotContain("class=\"shop-suggest\"", await PageAsync("/shopping"), StringComparison.Ordinal);
    }

    private ShoppingEntry Line(string name) => _list.GetAll().Single(e => e.Name == name);
}
