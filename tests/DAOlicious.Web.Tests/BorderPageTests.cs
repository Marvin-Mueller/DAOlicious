using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The allowances on the shopping list (docs/plans/shopping-abroad.md), end to end.</summary>
public sealed class BorderPageTests : IDisposable
{
    private static readonly Market German = new("node/1", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("node/2", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);

    private const string Row = "data-tour=\"shop-abroad\"";
    private static readonly Uri Page = new(ShoppingEndpoints.PagePath, UriKind.Relative);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-border-page-").FullName;
    private readonly BorderFactory _factory;
    private readonly ShoppingListStore _list;
    private readonly BorderTripStore _trips;

    public BorderPageTests()
    {
        var markets = new MarketStore(Path.Combine(_dir, MarketStore.FileName), Path.Combine(_dir, MarketStore.FavouritesFileName));
        File.WriteAllText(
            Path.Combine(_dir, MarketStore.FavouritesFileName),
            System.Text.Json.JsonSerializer.Serialize(new[] { German, Swiss }, System.Text.Json.JsonSerializerOptions.Web));
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _trips = new BorderTripStore(new HouseholdFolder(_dir));
        _factory = new BorderFactory(_dir, _list, markets, _trips);
        _ = _list.AddOwn("1.5 kg Hackfleisch");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task TheRow_AppearsAtAMarketAbroad_WhenALimitIsNear()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(Swiss.Id);
        Assert.DoesNotContain("shop-abroad", await client.GetStringAsync(Page), StringComparison.Ordinal);

        _list.ChooseTrip(German.Id);
        var page = await client.GetStringAsync(Page);
        Assert.Contains(Row, page, StringComparison.Ordinal);
        Assert.Contains("+0,5 kg", System.Net.WebUtility.HtmlDecode(page), StringComparison.Ordinal);
        Assert.Contains("1,5 von 1 kg", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FarFromEveryLimit_OnlyTheMenuLeadsToTheSheet()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        _trips.Choose([], 2, DateTimeOffset.UtcNow);
        using var party = await client.PostFormAsync(ShoppingEndpoints.PagePath, BorderEndpoints.PartyPath, [new("guests", "plus")]);

        var page = await client.GetStringAsync(Page);
        Assert.DoesNotContain(Row, page, StringComparison.Ordinal);
        Assert.Contains("1,5 von 3 kg", page, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"shop-abroad\" data-more-then", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATapOnAPerson_ChangesWhoComesAlong_ButTheLastOneStays()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        var people = _factory.Services.GetRequiredService<ProfileStore>().GetAll();
        _trips.Choose([.. people.Select(p => p.Id)], 0, DateTimeOffset.UtcNow);

        foreach (var person in people)
        {
            using var tap = await client.PostFormAsync(ShoppingEndpoints.PagePath, BorderEndpoints.PartyPath, [new("person", person.Id)]);
        }

        Assert.Equal([people[^1].Id], _trips.Get().Persons);
    }

    [Fact]
    public async Task ThePrice_StandsApart_WithItsCurrency()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        _ = _list.AddOwn("Olivenöl");
        _ = _factory.Services.GetRequiredService<ShoppingPriceStore>().Note([("Olivenöl", "60")], German.Name, DateTimeOffset.UtcNow);

        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page));
        Assert.Contains("≥ 60,00 €", page, StringComparison.Ordinal);
        Assert.Contains("mindestens 60,00 €", page, StringComparison.Ordinal);
        Assert.Contains("Ohne Preis: 1.5 kg Hackfleisch", page, StringComparison.Ordinal);
        Assert.Contains("data-zone=\"slip\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("ca. 60,00 für", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheCountLine_KeepsThePriceOfWhatIsBoughtAtHome()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        _ = _list.AddOwn("Olivenöl");
        _ = _list.AddOwn("Brot");
        _list.AddTripStop(Swiss.Id);
        _ = _list.SetLineMarket(ShoppingList.KeyOf("Brot"), Swiss.Id);
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        _ = prices.Note([("Olivenöl", "60")], German.Name, DateTimeOffset.UtcNow);
        _ = prices.Note([("Brot", "4")], Swiss.Name, DateTimeOffset.UtcNow);

        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page));
        Assert.Contains("≥ 60,00 €", page, StringComparison.Ordinal);
        Assert.Contains("mindestens 60,00 €", page, StringComparison.Ordinal);
        Assert.Contains("Ohne Preis: 1.5 kg Hackfleisch", page, StringComparison.Ordinal);
        Assert.Matches("data-count-roll=\"shop-cost\">ca\\. 4,00<", page);
    }

    [Fact]
    public async Task TheValueLimit_ShowsHowManyPeopleItIsFor()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        _ = _list.AddOwn("Olivenöl");
        _ = _factory.Services.GetRequiredService<ShoppingPriceStore>().Note([("Olivenöl", "60")], German.Name, DateTimeOffset.UtcNow);
        var person = _factory.Services.GetRequiredService<ProfileStore>().GetAll()[0].Id;

        _trips.Choose([person], 4, DateTimeOffset.UtcNow);
        var five = await client.GetStringAsync(Page);
        Assert.Contains("750 CHF", five, StringComparison.Ordinal);
        Assert.Equal(5, five.Split("<span data-on").Length - 1);
        Assert.DoesNotContain("abroad-people", five, StringComparison.Ordinal);

        _trips.Choose([person], 5, DateTimeOffset.UtcNow);
        var six = await client.GetStringAsync(Page);
        Assert.Equal(1, six.Split("<span data-on").Length - 1);
        Assert.Contains("data-count-roll=\"abroad-people\">6<", six, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAmountWithAComma_CountsLikeOneWithAPoint()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        _ = _list.AddOwn("1,5 kg Butter");

        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page));
        Assert.Equal(2, page.Split("1,5 von 1 kg").Length - 1);
    }

    [Fact]
    public async Task AboveTheValueLimit_TheRowSaysWhatToDo()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        _ = _list.AddOwn("Olivenöl");
        _ = _factory.Services.GetRequiredService<ShoppingPriceStore>().Note([("Olivenöl", "900")], German.Name, DateTimeOffset.UtcNow);

        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page));
        Assert.Matches("(?s)abroad__warn\">.*?</svg>Beim Zoll anmelden", page);
    }

    [Fact]
    public async Task HidingTheRow_CanBeUndone()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);

        using var hide = await client.PostFormAsync(ShoppingEndpoints.PagePath, BorderEndpoints.HidePath, [new("hidden", "1")]);
        Assert.DoesNotContain(Row, await client.GetStringAsync(Page), StringComparison.Ordinal);

        using var show = await client.PostFormAsync(ShoppingEndpoints.PagePath, BorderEndpoints.HidePath, [new("hidden", "0")]);
        Assert.Contains(Row, await client.GetStringAsync(Page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhatWentHomeByItself_StillCountsWhileTheTripRuns()
    {
        var client = _factory.CreateClient();
        var home = _factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.True(home.Pantry.Add("Salz", ShoppingDepartments.Other, today));
        _list.ChooseTrip(German.Id);
        _ = _list.AddOwn("Olivenöl");
        _ = _factory.Services.GetRequiredService<ShoppingPriceStore>().Note([("Olivenöl", "900")], German.Name, DateTimeOffset.UtcNow);
        _list.Toggle(ShoppingList.KeyOf("1.5 kg Hackfleisch"));
        _list.Toggle(ShoppingList.KeyOf("Olivenöl"));

        Assert.NotNull(TripPutAway.Run(home, DateTimeOffset.UtcNow + TripDone.AllBought, today));

        Assert.Empty(_list.GetAll());
        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page));
        Assert.Contains(Row, page, StringComparison.Ordinal);
        Assert.Contains("1,5 von 1 kg", page, StringComparison.Ordinal);
        Assert.Matches("(?s)abroad__warn\">.*?</svg>Beim Zoll anmelden", page);

        // Moving on to another shop is the same trip; the day after, the allowance starts anew.
        _list.ChooseTrip(Swiss.Id);
        Assert.Equal(2, TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow).Count);
        Assert.Empty(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow.AddDays(1)));

        _list.ChooseTrip(null);
        Assert.Empty(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow));
        _list.ChooseTrip(German.Id);
        Assert.Empty(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow));
        Assert.DoesNotContain(Row, await client.GetStringAsync(Page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhatWentHomeByItself_CountsOnce_AfterTheUndo()
    {
        var home = _factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.True(home.Pantry.Add("Salz", ShoppingDepartments.Other, today));
        _list.ChooseTrip(German.Id);
        _list.Toggle(ShoppingList.KeyOf("1.5 kg Hackfleisch"));
        var entry = Assert.IsType<HistoryEntry>(TripPutAway.Run(home, DateTimeOffset.UtcNow + TripDone.AllBought, today));
        _ = Assert.Single(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow));

        using var undo = await _factory.CreateClient().PostFormAsync(ShoppingEndpoints.PagePath, HistoryEndpoints.UndoPath, [new("id", entry.Id)]);

        Assert.Empty(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow));
        Assert.Equal(German.Id, Assert.Single(_list.GetAll()).BoughtAt);
    }

    [Fact]
    public async Task ALineAnUndoBringsBack_DoesNotCountForTheNextTrip()
    {
        var client = _factory.CreateClient();
        var home = _factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.True(home.Pantry.Add("Salz", ShoppingDepartments.Other, today));
        _list.ChooseTrip(German.Id);
        _list.Toggle(ShoppingList.KeyOf("1.5 kg Hackfleisch"));
        Assert.Contains("1,5 von 1 kg", System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page)), StringComparison.Ordinal);
        var entry = Assert.IsType<HistoryEntry>(TripPutAway.Run(home, DateTimeOffset.UtcNow + TripDone.AllBought, today));

        _list.ChooseTrip(null);
        _list.ChooseTrip(German.Id);
        using var undo = await client.PostFormAsync(ShoppingEndpoints.PagePath, HistoryEndpoints.UndoPath, [new("id", entry.Id)]);

        Assert.Equal(German.Id, Assert.Single(_list.GetAll()).BoughtAt);
        Assert.DoesNotContain("1,5 von 1 kg", System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page)), StringComparison.Ordinal);
    }

    private sealed class BorderFactory(string dir, ShoppingListStore list, MarketStore markets, BorderTripStore trips) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = Path.Combine(dir, "recipes.db") }));
            _ = builder.UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>().AddSingleton<IRecipeQuery>(new FakeRecipeQuery());
                _ = services.RemoveAll<ProfileStore>().AddSingleton(new ProfileStore(Path.Combine(dir, "profiles.json")));
                _ = services.RemoveAll<ShoppingListStore>().AddSingleton(list);
                _ = services.RemoveAll<ShoppingShareStore>().AddSingleton(new ShoppingShareStore(Path.Combine(dir, "shopping-share.json"), TimeProvider.System));
                _ = services.RemoveAll<MarketStore>().AddSingleton(markets);
                _ = services.RemoveAll<ShoppingPriceStore>().AddSingleton(new ShoppingPriceStore(Path.Combine(dir, "shopping-prices.json")));
                _ = services.RemoveAll<BorderTripStore>().AddSingleton(trips);
            });
        }
    }
}
