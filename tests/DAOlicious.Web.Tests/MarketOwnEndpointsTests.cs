using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Adding and removing own shops on the markets page (wish 48f).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task OwnShop_WithPlace_IsAFavouriteOnTheMapAndTheShoppingList()
    {
        var resp = await PostAsync("/einkauf/maerkte/eigener", new()
        {
            ["name"] = "Asia-Laden am Bahnhof",
            ["address"] = "Bahnhofplatz 3",
            ["kind"] = MarketKinds.Supermarket,
            ["lat"] = "47.37812",
            ["lon"] = "8.54012",
        });

        var market = Assert.Single(_markets.Favourites());
        Assert.Equal($"{MarketEndpoints.PagePath}?{MarketEndpoints.MarketParam}={Uri.EscapeDataString(market.Id)}", resp.Headers.Location?.OriginalString);
        var page = await PageAsync(MarketEndpoints.PagePath);
        Assert.Contains("Eigener Laden · Bahnhofplatz 3", page, StringComparison.Ordinal);
        Assert.Contains("maps.apple.com/?daddr=47.37812,8.54012", page, StringComparison.Ordinal);
        Assert.Contains("\"own\":true", page, StringComparison.Ordinal);
        Assert.Contains("Asia-Laden am Bahnhof entfernen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Asia-Laden am Bahnhof nicht mehr als Lieblingsmarkt", page, StringComparison.Ordinal);

        _ = _list.AddOwn("Reisnudeln");
        Assert.Contains("Asia-Laden am Bahnhof", await PageAsync(ShoppingEndpoints.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OwnShop_ByAddressOnly_StaysOffTheMap_AndRouteSearchesTheAddress()
    {
        _ = await PostAsync("/einkauf/maerkte/eigener", new() { ["name"] = "Hofladen", ["address"] = "Feldweg 1, Hinterdorf" });

        var page = await PageAsync(MarketEndpoints.PagePath);
        Assert.Contains("maps.apple.com/?daddr=Feldweg%201%2C%20Hinterdorf", page, StringComparison.Ordinal);
        Assert.DoesNotContain("\"own\":true", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OwnShop_WithoutName_ExplainsAndStoresNothing()
    {
        var resp = await PostAsync("/einkauf/maerkte/eigener", new() { ["name"] = "  ", ["address"] = "Feldweg 1" });

        Assert.Equal($"{MarketEndpoints.PagePath}?fehler=eigener", resp.Headers.Location?.OriginalString);
        Assert.Empty(_markets.Favourites());
        Assert.Contains("Name fehlt", await PageAsync(resp.Headers.Location!.OriginalString), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OwnShop_Remove_DeletesIt()
    {
        _ = await PostAsync("/einkauf/maerkte/eigener", new() { ["name"] = "Bauernhof Sonnenhang" });
        var id = Assert.Single(_markets.Favourites()).Id;

        _ = await PostAsync("/einkauf/maerkte/favorit", new() { ["id"] = id });

        Assert.Empty(_markets.Favourites());
        Assert.DoesNotContain("Bauernhof Sonnenhang", await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);
    }
}
