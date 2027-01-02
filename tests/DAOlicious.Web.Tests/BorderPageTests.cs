using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Currencies;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The allowances on the shopping list (docs/features/shopping-abroad.md), end to end.</summary>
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
        _ = _list.AddOwn("1.5 kg Hackfleisch", department: "meat-fish");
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
    public async Task AKindOfFoodMostlyCheaperElsewhere_StandsBesideItsHeading()
    {
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        var aisles = _factory.Services.GetRequiredService<ShoppingAisleMemory>();
        string[] dearer = ["Gurke", "Radieschen"];
        foreach (var item in (string[])["Lauch", "Fenchel", "Karotten", "Kürbis", "Zucchini", "Rüebli", "Salat", "Peperoni", .. dearer])
        {
            aisles.Remember(item, "produce", DateTimeOffset.UtcNow);
            _ = prices.Note([(item, dearer.Contains(item) ? "9" : "2")], German.Name, DateTimeOffset.UtcNow);
            _ = prices.Note([(item, "6")], Swiss.Name, DateTimeOffset.UtcNow);
        }

        _ = _list.AddOwn("Spinat", department: "produce");
        _list.ChooseTrip(Swiss.Id);
        var client = _factory.CreateClient();
        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page));
        Assert.Contains("data-testid=\"shop-kind\"", page, StringComparison.Ordinal);
        Assert.Contains("Meist günstiger bei EDEKA als bei Migros", page, StringComparison.Ordinal);
        // The sheet shows what speaks against it as well.
        Assert.All(dearer, item => Assert.Contains(item, page, StringComparison.Ordinal));

        _list.ChooseTrip(German.Id);
        Assert.DoesNotContain("data-testid=\"shop-kind\"", await client.GetStringAsync(Page), StringComparison.Ordinal);

        // Without a trip the shop the line is planned for counts: nothing to say at the cheaper one.
        _list.ChooseTrip(null);
        Assert.Contains("data-testid=\"shop-kind\"", await client.GetStringAsync(Page), StringComparison.Ordinal);
        _ = _list.SetLineMarket(ShoppingList.KeyOf("Spinat"), German.Id);
        Assert.DoesNotContain("data-testid=\"shop-kind\"", await client.GetStringAsync(Page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FarFromEveryLimit_OnlyTheMenuLeadsToTheSheet()
    {
        // A week without a public holiday, which would be worth a word.
        await using var factory = At("2027-01-11");
        var client = factory.CreateClient();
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
        Assert.Matches("data-count-roll=\"shop-cost\">ca\\. 4,00(\u00a0|&#xA0;)CHF<", page);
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
    public async Task TheGain_StandsBesideTheSum_AndTheCarCanBeLeftOut()
    {
        var client = _factory.CreateClient();
        _list.ChooseTrip(German.Id);
        _ = _list.AddOwn("Olivenöl");
        _ = _list.AddOwn("Waschmittel");
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        _ = prices.Note([("Olivenöl", "10"), ("Waschmittel", "10")], German.Name, DateTimeOffset.UtcNow);
        Assert.DoesNotContain("trip-worth", await client.GetStringAsync(Page), StringComparison.Ordinal);

        _ = prices.Note([("Olivenöl", "40"), ("Waschmittel", "40")], Swiss.Name, DateTimeOffset.UtcNow);
        var page = await TextOf(client, Page);
        Assert.Matches("data-count-roll=\"abroad-gain\">\\+\\d+\u00a0CHF<", page);
        Assert.Contains("Lohnt sich: ca. ", page, StringComparison.Ordinal);
        Assert.Matches("Auto, 9\\d km", page);
        Assert.Contains("2 von 3 Artikeln verglichen", page, StringComparison.Ordinal);

        using var walk = await client.PostFormAsync(ShoppingEndpoints.PagePath, BorderEndpoints.CarPath, [new("car", "0")]);
        page = await TextOf(client, Page);
        Assert.DoesNotMatch("Auto, 9\\d km", page);
        Assert.Contains("name=\"car\" value=\"1\" aria-pressed=\"false\"", page, StringComparison.Ordinal);
        Assert.Contains("Mit dem Auto", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2027-01-02", "Mittwoch")] // Epiphany, a holiday in the south of Germany
    [InlineData("2027-01-06", null)] // on the day itself the market's own line says it
    [InlineData("2027-01-11", null)]
    public async Task AHolidayAtTheShopAbroad_IsNamedBeforeTheTrip(string today, string? day)
    {
        await using var factory = At(today);
        _list.ChooseTrip(German.Id);

        var page = await TextOf(factory.CreateClient(), Page);

        Assert.Equal(day is not null, page.Contains("abroad-closing", StringComparison.Ordinal));
        Assert.Equal(day is not null, page.Contains(day + ": Feiertag, EDEKA ist zu", StringComparison.Ordinal));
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
    public async Task PricesOfTwoCurrencies_AddUpInTheOwnOne_WhichTheSettingsChange()
    {
        var client = _factory.CreateClient();
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        _ = prices.Note([("Butter", "2.00")], German.Name, DateTimeOffset.UtcNow);
        _ = prices.Note([("Butter", "9.00")], Swiss.Name, DateTimeOffset.UtcNow);
        _ = _list.AddOwn("Butter");
        _list.ChooseTrip(Swiss.Id);

        var page = await TextOf(client, Page);
        Assert.Contains("9,00\u00a0CHF", page, StringComparison.Ordinal);
        Assert.Contains("Edeka Demo 2,00\u00a0\u20ac \u2248\u00a01,", page, StringComparison.Ordinal);

        var settings = new Uri("/profile", UriKind.Relative);
        Assert.Contains("currency-row", await client.GetStringAsync(settings), StringComparison.Ordinal);
        using var chosen = await client.PostFormAsync("/profile", CurrencyEndpoints.Path, [new("currency", Currency.Euro)]);
        page = await TextOf(client, Page);
        Assert.Contains("Migros Demo", page, StringComparison.Ordinal);
        Assert.Contains("\u2248 9,", page, StringComparison.Ordinal); // 9 francs are a little more in euros
        using var back = await client.PostFormAsync("/profile", CurrencyEndpoints.Path, [new("currency", Currency.Franc)]);
        Assert.Null(_factory.Services.GetRequiredService<PlanSettingsStore>().Get().Currency);
    }

    [Fact]
    public async Task NotedPrices_KeepTheCurrencyOfTheirField_AndNoConvertedAmountIsPaid()
    {
        var client = _factory.CreateClient();
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        _ = prices.Note([("Butter", "2.00")], German.Name, DateTimeOffset.UtcNow);
        _ = prices.Note([("Milch", "1.50")], Swiss.Name, DateTimeOffset.UtcNow);
        foreach (var name in (string[])["Butter", "Milch", "Brot"])
        {
            _ = _list.AddOwn(name);
            _list.SetDone([(ShoppingList.KeyOf(name), true)]);
        }

        // No market chosen: the fields are in francs, so two euros are only a hint there.
        var page = await TextOf(client, Page);
        Assert.Contains("name=\"currency\" value=\"CHF\"", page, StringComparison.Ordinal);
        Assert.DoesNotMatch("value=\"1,8\\d\"", page);
        Assert.Matches("placeholder=\"1,8\\d\"", page);
        Assert.Contains("value=\"1,50\"", page, StringComparison.Ordinal);

        using var saved = await client.PostFormAsync(
            ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path, [new("currency", "CHF"), new("name", "Butter"), new("price", ""), new("name", "Brot"), new("price", "4.00")]);
        Assert.Equal((4.00m, "CHF"), prices.Stored().Where(p => p.Name == "Brot").Select(p => (p.Amount, p.Currency)).Single());
        Assert.Equal((2.00m, German.Name), prices.Stored().Where(p => p.Name == "Butter").Select(p => (p.Amount, p.Market)).Single());

        _list.ChooseTrip(German.Id);
        Assert.Contains("value=\"2,00\"", await TextOf(client, Page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACheaperPriceForAnotherPack_NamesWhatWasCompared()
    {
        var client = _factory.CreateClient();
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        _ = prices.Note([("Nudeln", "1.50", new PackSize(1000, PackSize.Grams))], German.Name, DateTimeOffset.UtcNow);
        _ = prices.Note([("Nudeln", "1.80", new PackSize(500, PackSize.Grams))], Swiss.Name, DateTimeOffset.UtcNow);
        _ = _list.AddOwn("Nudeln");
        _list.ChooseTrip(Swiss.Id);

        Assert.Matches("(?s)data-testid=\"price-gap\".*?6\\d\\s?%.*?1,[34]\\d\u00a0CHF/kg", await TextOf(client, Page));
    }

    [Fact]
    public async Task ABudget_KeepsItsWorth_WhenTheCurrencyChanges()
    {
        var client = _factory.CreateClient();
        var prices = _factory.Services.GetRequiredService<ShoppingPriceStore>();
        _ = prices.Note([("Butter", "2.00")], German.Name, DateTimeOffset.UtcNow);
        var settings = _factory.Services.GetRequiredService<PlanSettingsStore>();
        settings.SetBudget(120m); // from before a budget had a currency
        var week = new Uri("/week", UriKind.Relative);

        using var chosen = await client.PostFormAsync("/profile", CurrencyEndpoints.Path, [new("currency", Currency.Euro)]);
        Assert.Equal((120m, "CHF"), (settings.Get().WeeklyBudget, settings.Get().BudgetCurrency));
        var page = await TextOf(client, week);
        Assert.DoesNotContain("120,00", page, StringComparison.Ordinal);
        Assert.Matches("1[23]\\d,\\d\\d\u00a0€", page);

        using var saved = await client.PostFormAsync("/week", PlanBudgetEndpoints.Path, [new("amount", "100")]);
        Assert.Equal((100m, "EUR"), (settings.Get().WeeklyBudget, settings.Get().BudgetCurrency));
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
        _ = _list.AddOwn("Crevetten"); // typed by hand: no department is stored
        _ = _factory.Services.GetRequiredService<ShoppingPriceStore>().Note([("Olivenöl", "900")], German.Name, DateTimeOffset.UtcNow);
        _list.Toggle(ShoppingList.KeyOf("1.5 kg Hackfleisch"));
        _list.Toggle(ShoppingList.KeyOf("Crevetten"));
        _list.Toggle(ShoppingList.KeyOf("Olivenöl"));

        Assert.NotNull(TripPutAway.Run(home, DateTimeOffset.UtcNow + TripDone.AllBought, today));

        Assert.Empty(_list.GetAll());
        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page));
        Assert.Contains(Row, page, StringComparison.Ordinal);
        Assert.Contains("1,5 von 1 kg", page, StringComparison.Ordinal);
        Assert.Matches("(?s)went-home__freeze\">.*?1.5 kg Hackfleisch, Crevetten gleich einfrieren", page);
        Assert.Matches("(?s)abroad__warn\">.*?</svg>Beim Zoll anmelden", page);

        // Moving on to another shop is the same trip; the day after, the allowance starts anew.
        _list.ChooseTrip(Swiss.Id);
        Assert.Equal(3, TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow).Count);
        Assert.Empty(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow.AddDays(1)));

        _list.ChooseTrip(null);
        Assert.Empty(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow));
        // A second trip on the same day: the allowances are per day, so the first one still counts.
        _list.ChooseTrip(German.Id);
        Assert.Equal(3, TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow).Count);
        Assert.Contains("1,5 von 1 kg", System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page)), StringComparison.Ordinal);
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
    public async Task ALineAnUndoBringsBack_CountsOnce_OnTheNextTripOfTheDay()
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
        Assert.Empty(TripPutAway.OfRunningTrip(_list, home.History, DateTimeOffset.UtcNow));
        Assert.Contains("1,5 von 1 kg", System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(Page)), StringComparison.Ordinal);
    }

    private static async Task<string> TextOf(HttpClient client, Uri page) =>
        System.Net.WebUtility.HtmlDecode(await client.GetStringAsync(page));

    private BorderFactory At(string day) => new(
        _dir, _list, new MarketStore(Path.Combine(_dir, MarketStore.FileName), Path.Combine(_dir, MarketStore.FavouritesFileName)), _trips,
        new BorderFactory.FixedClock(DateTimeOffset.Parse(day + "T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture)));
}
