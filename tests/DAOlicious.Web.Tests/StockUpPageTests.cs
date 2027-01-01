using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The suggestion to stock up on the shopping list, from the page to what the household's rhythm learns.</summary>
public sealed class StockUpPageTests : IDisposable
{
    private static readonly Market German = new("node/1", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("node/2", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly PackSize Kilo = new(1000, PackSize.Grams);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-stock-page-").FullName;
    private readonly ShoppingListStore _list;
    private readonly BorderFactory _factory;

    public StockUpPageTests()
    {
        var markets = new MarketStore(Path.Combine(_dir, MarketStore.FileName), Path.Combine(_dir, MarketStore.FavouritesFileName));
        File.WriteAllText(
            Path.Combine(_dir, MarketStore.FavouritesFileName),
            System.Text.Json.JsonSerializer.Serialize(new[] { German, Swiss }, System.Text.Json.JsonSerializerOptions.Web));
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"))
        {
            Habits = new BuyingHabitStore(new HouseholdFolder(_dir), _ => DateOnly.FromDateTime(DateTime.UtcNow)),
        };
        _factory = new BorderFactory(_dir, _list, markets, new BorderTripStore(new HouseholdFolder(_dir)));
        _ = _list.AddOwn("Milch");
        var now = DateTimeOffset.UtcNow;
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        _ = prices.Note([("Reis", "2", Kilo)], German.Name, now, "EUR");
        _ = prices.Note([("Reis", "4", Kilo)], Swiss.Name, now, "CHF");
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        _ = Home.Habits.Buy([.. new[] { -28, -21, -14, -7 }.Select(d =>
            new BoughtItem(ShoppingList.KeyOf("Reis"), "Reis", "pantry", true, today.AddDays(d)))]);
    }

    private HouseholdStores Home => _factory.Services.GetRequiredService<HouseholdRegistry>().Home;

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task OneTap_PutsTheStockOnTheList_AndTheRowIsGone()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(Swiss.Id);
        Assert.DoesNotContain("id=\"shop-stock\"", await Text(client), StringComparison.Ordinal);

        _list.ChooseTrip(German.Id);
        var page = await Text(client);
        Assert.Contains("1 Vorschlag auf Vorrat", page, StringComparison.Ordinal);
        Assert.Contains("6\u00a0kg", page, StringComparison.Ordinal);

        using var unknown = await client.PostFormAsync(ShoppingEndpoints.PagePath, StockUpEndpoints.Path, [new("key", "MILCH")]);
        Assert.DoesNotContain(_list.GetAll(), e => StockBatch.Packs(e) > 1);
        using var taken = await client.PostFormAsync(ShoppingEndpoints.PagePath, StockUpEndpoints.Path, [new("key", ShoppingList.KeyOf("Reis"))]);
        Assert.DoesNotContain("id=\"shop-stock\"", await taken.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var line = Assert.Single(_list.GetAll(), e => StockBatch.Packs(e) == 6);
        Assert.Equal((6, "kg", German.Id), (line.Amount, line.Unit, line.MarketId));

        Assert.Contains("≥ 12,00 €", await Text(client), StringComparison.Ordinal);

        _list.Toggle(ShoppingList.KeyOf("Reis"));
        Assert.Equal(6, Assert.Single(Home.Habits.All()).Bought[^1].Packs);

        // Bought, it is not offered again: neither beside the ticked line nor once that is gone.
        Assert.DoesNotContain("id=\"shop-stock\"", await Text(client), StringComparison.Ordinal);
        _list.RemoveDone();
        Assert.DoesNotContain("id=\"shop-stock\"", await Text(client), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOpenLine_BecomesTheStock_AndALaterPurchaseIsASingleOne()
    {
        var client = _factory.CreateClient();
        _ = _list.AddOwn("Reis");
        _ = _list.AddOwn("Reis");
        _list.ChooseTrip(German.Id);
        using var taken = await client.PostFormAsync(ShoppingEndpoints.PagePath, StockUpEndpoints.Path, [new("key", ShoppingList.KeyOf("Reis"))]);
        var line = Assert.Single(_list.GetAll(), e => e.Name == "Reis");
        Assert.Equal((6, "kg"), (line.Amount, line.Unit));
        _list.Toggle(ShoppingList.KeyOf("Reis"));

        // The ticked stock is still on the list when a receipt of a later day names the item again.
        _ = _list.AddOwn("Reis");
        _ = _list.NoteBought(["Reis"], DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10));
        Assert.Equal([6, 1], Assert.Single(Home.Habits.All()).Bought.TakeLast(2).Select(p => p.Packs));
    }

    private static async Task<string> Text(HttpClient client) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative)));
}
