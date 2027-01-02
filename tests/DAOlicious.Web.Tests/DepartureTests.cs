using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Reminders;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>What to take along before a trip across the border, on the start page and in the daily reminder.</summary>
public sealed class DepartureTests : IDisposable
{
    private const string Chips = "data-testid=\"take-along\"";
    private static readonly Market German = new("node/1", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("node/2", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);

    /// <summary>Wednesday of a week without a public holiday, on which a shop would be closed.</summary>
    private static readonly DateTimeOffset Now = new(2027, 1, 13, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-departure-").FullName;
    private readonly ShoppingListStore _list;
    private readonly BorderFactory _factory;
    private readonly HttpClient _client;

    public DepartureTests()
    {
        var favourites = Path.Combine(_dir, MarketStore.FavouritesFileName);
        File.WriteAllText(favourites, System.Text.Json.JsonSerializer.Serialize(new[] { German, Swiss }, System.Text.Json.JsonSerializerOptions.Web));
        var clock = new BorderFactory.FixedClock(Now);
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json")) { Clock = clock };
        _factory = new BorderFactory(_dir, _list, new MarketStore(Path.Combine(_dir, MarketStore.FileName), favourites), new BorderTripStore(new HouseholdFolder(_dir)), clock);
        _client = _factory.CreateClient();
        _ = _list.AddOwn("Hackfleisch", department: "meat-fish");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private static DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);

    private HouseholdStores Home => _factory.Services.GetRequiredService<HouseholdRegistry>().Home;

    private async Task<string> Start() => WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/", UriKind.Relative)));

    private ExportSlip StampedSlip()
    {
        var slip = Home.ExportSlips.Add(ExportSlip.Of(German, Today.AddDays(-9), 80m, "CH")!);
        Home.ExportSlips.Stamp(slip.Id, stamped: true, Now);
        return slip;
    }

    private void ShopsOn(Market market, DateOnly day) => Home.WalkOrders.Record(
        from weeks in Enumerable.Range(1, ShoppingDay.MinWeeks)
        from line in Enumerable.Range(0, ShoppingDay.MinLines)
        select new WalkTick(market.Id, $"item{line}", "other", new DateTimeOffset(day.AddDays(-7 * weeks), new TimeOnly(12, line), TimeSpan.Zero)));

    [Theory]
    [InlineData(0, "Mitnehmen")]
    [InlineData(1, "Morgen mitnehmen")]
    [InlineData(2, null)]
    public async Task FromTheDayBefore_TheStartPageSaysWhatToTake_UntilItIsPacked(int inDays, string? label)
    {
        _ = StampedSlip();
        ShopsOn(German, Today.AddDays(inDays));
        var page = await Start();
        if (label is null)
        {
            Assert.DoesNotContain(Chips, page, StringComparison.Ordinal);
            return;
        }

        Assert.Contains($">{label}</span>", page, StringComparison.Ordinal);
        Assert.Contains("Kühltasche", page, StringComparison.Ordinal);
        foreach (var item in TakeAlong.All)
        {
            using var tap = await _client.PostFormAsync("/", SlipEndpoints.PackPath, [new("pack", item), new(SlipEndpoints.TodayField, "1")]);
            Assert.Equal("/", tap.RequestMessage!.RequestUri!.AbsolutePath);
        }

        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);

        // Choosing the shop afterwards does not ask for it all again.
        _list.ChooseTrip(German.Id);
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingToTake_WithoutAPaperSlip_AtAShopAtHome_OrOnceShoppingHasBegun()
    {
        ShopsOn(German, Today);
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);
        var slip = StampedSlip();
        Assert.Contains(Chips, await Start(), StringComparison.Ordinal);

        _list.ChooseTrip(Swiss.Id); // today it goes elsewhere
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);
        _list.ChooseTrip(German.Id);
        Assert.Contains(Chips, await Start(), StringComparison.Ordinal);

        Home.ExportSlips.GoDigital(slip.Id, true);
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);
        Home.ExportSlips.Stamp(slip.Id, stamped: true, Now);
        Home.WalkOrders.Record([new WalkTick(Swiss.Id, "brot", "bakery", Now)]);
        Assert.Contains(Chips, await Start(), StringComparison.Ordinal); // bread at home, the trip is still ahead
        Home.WalkOrders.Record([new WalkTick(German.Id, "brot", "bakery", Now)]);
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATickWithoutAChosenMarket_EndsTheDayToo()
    {
        _ = StampedSlip();
        ShopsOn(German, Today);
        Home.WalkOrders.Record([new WalkTick("", "brot", "bakery", Now.AddDays(-1))]);
        Assert.Contains(Chips, await Start(), StringComparison.Ordinal); // yesterday's says nothing about today
        Home.WalkOrders.Record([new WalkTick("", "milch", "dairy", Now)]);
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PackedOnTheMorningBefore_IsNotAskedAgain_WhenTheShopIsChosenOnTheDay()
    {
        _ = StampedSlip();
        ShopsOn(German, Today);
        var morningBefore = new DateTimeOffset(Today.AddDays(-1), new TimeOnly(10, 0), TimeSpan.Zero);
        foreach (var item in TakeAlong.All)
        {
            Home.BorderTrip.Pack(item, true, null, morningBefore);
        }

        _list.ChooseTrip(German.Id);
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);

        // Packed two days ago was for another trip.
        Home.BorderTrip.Pack(TakeAlong.Id, true, null, morningBefore.AddDays(-1));
        Assert.Contains(Chips, await Start(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATripChosenTheEveningBefore_IsTheTripOfTheDay_UntilSomebodyShoppedOnIt()
    {
        _ = StampedSlip();
        ShopsOn(German, Today.AddDays(3)); // not the usual day
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);

        var evening = new DateTimeOffset(Today.AddDays(-1), new TimeOnly(20, 0), TimeSpan.Zero);
        await File.WriteAllTextAsync(Path.Combine(_dir, ShoppingListStore.TripFileName),
            System.Text.Json.JsonSerializer.Serialize(new[] { new ShoppingTrip(German.Id, StartedAt: evening) }, System.Text.Json.JsonSerializerOptions.Web));
        Assert.Contains(">Mitnehmen</span>", await Start(), StringComparison.Ordinal);

        // Shopped there yesterday already: the market simply stays chosen.
        Home.WalkOrders.Record([new WalkTick(German.Id, "brot", "bakery", evening.AddMinutes(30))]);
        Assert.DoesNotContain(Chips, await Start(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMarketAtHomeLeftChosenAfterYesterdaysShopping_DoesNotOverruleTheUsualDay()
    {
        _ = StampedSlip();
        ShopsOn(German, Today);
        var evening = new DateTimeOffset(Today.AddDays(-1), new TimeOnly(17, 0), TimeSpan.Zero);
        await File.WriteAllTextAsync(Path.Combine(_dir, ShoppingListStore.TripFileName),
            System.Text.Json.JsonSerializer.Serialize(new[] { new ShoppingTrip(Swiss.Id, StartedAt: evening) }, System.Text.Json.JsonSerializerOptions.Web));
        Home.WalkOrders.Record([new WalkTick(Swiss.Id, "brot", "bakery", evening.AddMinutes(30))]);

        Assert.Contains(">Mitnehmen</span>", await Start(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)] // open on holidays too, as at a station
    public async Task OnAPublicHoliday_TheUsualDayCountsOnlyWhereTheShopIsOpen(int openDays, bool take)
    {
        var epiphany = Now.AddDays(-7);
        var shop = German with { Hours = [.. Enumerable.Range(0, openDays).Select(d => new MarketHours(d, "08:00", "20:00"))] };
        var favourites = Path.Combine(_dir, MarketStore.FavouritesFileName);
        await File.WriteAllTextAsync(favourites, System.Text.Json.JsonSerializer.Serialize(new[] { shop, Swiss }, System.Text.Json.JsonSerializerOptions.Web));
        await using var factory = new BorderFactory(_dir, _list, new MarketStore(Path.Combine(_dir, MarketStore.FileName), favourites),
            new BorderTripStore(new HouseholdFolder(_dir)), new BorderFactory.FixedClock(epiphany));
        _ = StampedSlip();
        ShopsOn(German, Today.AddDays(-7)); // the last time a week before the holiday

        var page = await factory.CreateClient().GetStringAsync(new Uri("/", UriKind.Relative));
        Assert.Equal(take, page.Contains(Chips, StringComparison.Ordinal));
    }

    [Fact]
    public void TheReminder_NamesTheThingsFirst_AndOnlyForThoseWhoWantIt()
    {
        var lines = new ReminderLines(["Lachs"], []) { Take = new TakeLine(Today.AddDays(1), TakeAlong.All, [TakeAlong.CoolBag]) };
        var body = ReminderText.Message(lines, Today, Texts.For(UiLanguage.German)).Body;
        Assert.StartsWith("Morgen mitnehmen: Scheine, Ausweis\n", body, StringComparison.Ordinal);
        Assert.Null(lines.Only([ReminderKind.Thaw]).Take);
        Assert.False(lines.Only([ReminderKind.TakeAlong]).IsEmpty);
    }
}
