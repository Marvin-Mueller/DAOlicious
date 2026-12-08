using System.Net;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Our product" in the item sheet, through the endpoint and on the list (wish 11c).</summary>
public sealed partial class ShoppingEndpointsTests
{
    private ShoppingProductStore Products => new(new HouseholdFolder(_dir));

    [Fact]
    public async Task Product_SetInTheSheet_ShowsOnTheLine()
    {
        _ = await PostAsync(ShoppingEndpoints.PagePath, "/einkauf/eigener", new() { ["name"] = "Hafermilch", ["department"] = "" });

        var resp = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.ProductPath,
            new() { ["name"] = "Hafermilch", ["product"] = "Oatly Barista 1 l", ["market"] = "" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("Oatly Barista 1 l", ShoppingProductStore.For(Products.All(), "hafermilch")!.Product);
        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("Unser Produkt: Oatly Barista 1 l", html, StringComparison.Ordinal);
        Assert.Contains("data-product=\"Oatly Barista 1 l\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Product_ForAMarketThatIsNotTheHouseholds_IsIgnored()
    {
        var resp = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.ProductPath,
            new() { ["name"] = "Hafermilch", ["product"] = "Oatly", ["market"] = "node/999" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Empty(Products.All());
    }
}
