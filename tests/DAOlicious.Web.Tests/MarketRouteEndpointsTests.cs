using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The route through the trip's markets on the page and the order post (48d, docs/features/multi-market-trip.md).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task Two_markets_show_the_route_link_and_what_each_part_and_the_round_comes_to()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        var prices = new ShoppingPriceStore(Path.Combine(_dir, ShoppingPriceStore.FileName));
        _ = prices.Note([("Reisnudeln", "3.00"), ("Kokosmilch", "2.10")], "Migros Limmatplatz", DateTimeOffset.UtcNow);
        _ = _list.AddOwn("Reisnudeln");
        _ = _list.AddOwn("Kokosmilch");
        _ = _list.AddOwn("Brot");

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/1", ["step"] = "add" });
        Assert.DoesNotContain("trip-route", await PageAsync("/shopping"), StringComparison.Ordinal); // one market: its own "Weg" is enough

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "way/2", ["step"] = "add" });
        _ = await PostAsync(ShoppingMarketEndpoints.LineMarketPath, new() { ["key"] = DAOlicious.Data.ShoppingList.KeyOf("Brot"), ["market"] = "way/2" });
        var html = await PageAsync("/shopping");
        Assert.Contains("https://maps.apple.com/directions?destination=47.38%2C8.54&waypoint=47.384%2C8.531", html, StringComparison.Ordinal);
        Assert.Matches("Ganze Runde ca. 5[.,]10, für 2 von 3 Artikeln", html);
        Assert.Matches("2 offen<span class=\"market-section__cost\" data-testid=\"section-cost\"> · ca. 5[.,]10</span>", html); // with the lines bought anywhere
        Assert.Contains("1 offen</span>", html, StringComparison.Ordinal); // no price for the bread: no cost

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["step"] = "order" });
        Assert.Equal(["node/1", "way/2"], _list.TripMarketIds().Order(StringComparer.Ordinal));
    }
}
