using System.Text.RegularExpressions;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The trip choice on the shopping page itself (markets from <see cref="MarketStoreTests.SampleJson"/>).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task EmptyShoppingList_ChosenMarket_StaysVisibleWithAWayBack()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        Assert.Equal("node/1", _list.TripMarketId());

        var html = await PageAsync("/shopping");
        Assert.Contains("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
        Assert.Contains("Ohne Markt", html, StringComparison.Ordinal);
        Assert.Contains("Coop City", html, StringComparison.Ordinal);

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        Assert.Null(_list.TripMarketId());
        html = await PageAsync("/shopping");
        Assert.DoesNotContain("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheClosedLine_NamesAMarketOnlyWhenItIsChosen()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        Assert.Contains("Markt wählen", Line(await PageAsync("/shopping")), StringComparison.Ordinal);
        Assert.DoesNotContain("Migros", Line(await PageAsync("/shopping")), StringComparison.Ordinal);

        _list.ChooseTrip("node/1");
        Assert.DoesNotContain("Markt wählen", Line(await PageAsync("/shopping")), StringComparison.Ordinal);
        Assert.Contains("Migros", Line(await PageAsync("/shopping")), StringComparison.Ordinal);

        static string Line(string html)
        {
            var from = html.IndexOf("trip-market__fold", StringComparison.Ordinal);
            return html[from..html.IndexOf("</summary>", from, StringComparison.Ordinal)];
        }
    }

    [Fact]
    public async Task WithLogos_TheLineShowsTheChainsLogo_AndServesIt()
    {
        var logos = Directory.CreateDirectory(Path.Combine(_dir, "market-logos")).FullName;
        await File.WriteAllTextAsync(Path.Combine(logos, "migros.svg"), """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 10"/>""");
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        Assert.DoesNotContain("market-logo__img", await PageAsync("/shopping"), StringComparison.Ordinal); // no setting

        await using var factory = _factory.WithWebHostBuilder(b => b.UseSetting(MarketLogos.PathKey, logos));
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/shopping", UriKind.Relative));

        var logo = LogoTag().Match(html);
        Assert.Contains("alt=\"Migros\"", logo.Value, StringComparison.Ordinal);
        Assert.Contains("width=\"96\"", logo.Value, StringComparison.Ordinal);
        Assert.Contains("<span class=\"market-line__name\">Coop</span>", html, StringComparison.Ordinal); // no file: its name
        using var file = await client.GetAsync(new Uri(logo.Groups[1].Value, UriKind.Relative));
        Assert.Equal("image/svg+xml", file.Content.Headers.ContentType?.MediaType);
        Assert.True(file.Headers.CacheControl?.Private);

        // A second household: the names are back and the file is no longer served.
        _ = factory.Services.GetRequiredService<HouseholdIndex>().Create("Weitere");
        Assert.DoesNotContain("market-logo__img", await client.GetStringAsync(new Uri("/shopping", UriKind.Relative)), StringComparison.Ordinal);
        using var gone = await client.GetAsync(new Uri(logo.Groups[1].Value, UriKind.Relative));
        Assert.NotEqual("image/svg+xml", gone.Content.Headers.ContentType?.MediaType);
    }

    [GeneratedRegex("<img class=\"market-logo__img ?\" src=\"([^\"]+)\"[^>]*>")]
    private static partial Regex LogoTag();

    [Fact]
    public async Task ATile_GoesThereAndNeverEndsTheTrip_WithoutAMarketEndsAllStops()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        var tile = new Dictionary<string, string> { ["id"] = "node/1", ["step"] = "now" };
        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, tile);
        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, tile); // from a page that was not refreshed yet
        Assert.Equal(["node/1"], _list.TripMarketIds());

        _list.AddTripStop("way/2");
        tile["id"] = "way/2";
        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, tile);
        Assert.Equal(["way/2", "node/1"], _list.TripMarketIds());

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "" });
        Assert.Empty(_list.TripMarketIds());
    }

    [Fact]
    public async Task WithoutFavourites_TheChosenChainSuggestsMarkets_AndATripMakesItAFavourite()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        var before = await PageAsync("/shopping");
        Assert.DoesNotContain("Aus deinen Ketten", before, StringComparison.Ordinal);

        _ = await PostAsync("/shopping/markets/chains", new() { ["kette"] = "migros" });
        var html = await PageAsync("/shopping");

        Assert.Contains("Aus deinen Ketten in der Nähe", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Coop City", html, StringComparison.Ordinal);

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });

        Assert.Equal("node/1", _list.TripMarketId());
        Assert.Contains("node/1", _markets.FavouriteIds());
        html = await PageAsync("/shopping");
        Assert.Contains("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Aus deinen Ketten", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Trip_ForAMarketThatWasNeverLoaded_ChangesNothing()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/999" });

        Assert.Null(_list.TripMarketId());
        Assert.Empty(_markets.FavouriteIds());
    }

    [Theory]
    [InlineData("migros", "Migros Limmatplatz", "coop", "Migros")]
    [InlineData("migros", "Migros Limmatplatz", "migros", "Migros Limmatplatz")] // two of a chain: only the full name tells them apart
    [InlineData("demo", "Quartiermarkt", "coop", "Quartiermarkt")]
    [InlineData("", "Hofladen", "", "Hofladen")]
    public void TheMarketLine_SaysWhatPeopleCallTheMarket(string chain, string name, string otherChain, string expected)
    {
        var market = new Shopping.Market("node/1", chain, name, "", "", 0, 0, null);
        var other = market with { Id = "node/2", Chain = otherChain, Name = "Other" };

        Assert.Equal(expected, Shopping.MarketChains.ShortName(market, [market, other]));
    }

    [Fact]
    public async Task AClosedMarket_SaysSo_AndAnOpenOneSaysNothing()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketWith("""[{"day":0,"from":"00:00","to":"24:00"},{"day":1,"from":"00:00","to":"24:00"},{"day":2,"from":"00:00","to":"24:00"},{"day":3,"from":"00:00","to":"24:00"},{"day":4,"from":"00:00","to":"24:00"},{"day":5,"from":"00:00","to":"24:00"},{"day":6,"from":"00:00","to":"24:00"}]"""));
        _markets.ToggleFavourite("node/1");
        Assert.DoesNotContain("market-line__shut", await PageAsync("/shopping"), StringComparison.Ordinal);

        _markets.ToggleFavourite("node/1");
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketWith("[]"));
        _markets.ToggleFavourite("node/1");
        Assert.Contains("market-line__shut", await PageAsync("/shopping"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheUnfoldedMarket_OffersTheOthersAsTiles_AndItsHoursAsAWeek()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        var html = await PageAsync("/shopping");
        Assert.Equal(2, Tiles(html, "type=\"submit\""));
        Assert.Equal(0, Tiles(html, "aria-current"));

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        html = await PageAsync("/shopping");
        Assert.Equal(1, Tiles(html, "aria-current"));
        Assert.Equal(2, Tiles(html, "type=\"submit\"")); // the other market, and "Ohne Markt"

        _markets.ToggleFavourite("node/1");
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketWith("""[{"day":0,"from":"07:30","to":"21:00"}]"""));
        _markets.ToggleFavourite("node/1");
        html = await PageAsync("/shopping");
        Assert.Equal(7, html.Split("class=\"market-week__day\"").Length - 1);
        Assert.Contains("7:30–<wbr>21", html, StringComparison.Ordinal);
    }

    private static int Tiles(string html, string with)
    {
        var from = html.IndexOf("class=\"market-tiles\"", StringComparison.Ordinal);
        var tiles = html[from..html.IndexOf("popovertarget=\"shop-markets\"", from, StringComparison.Ordinal)];
        return tiles.Split(with).Length - 1;
    }

    private static string MarketWith(string hours)
    {
        return $$"""
            {"loadedAt":"2026-12-07T08:00:00+00:00","radiusM":1500,"origin":"location","markets":[
              {"id":"node/1","chain":"migros","name":"Migros Limmatplatz","address":"","openingHours":"","hours":{{hours}},"hoursComplete":true,"lat":47.38,"lon":8.53,"distanceM":100}]}
            """;
    }
}
