using System.Globalization;
using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Currencies;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>Prices in two currencies (ADR 0102): what they were paid in, the rate, sums and comparisons.</summary>
public sealed class CurrencyTests : IDisposable
{
    private static readonly Market German = new("de", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("ch", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly Market Unknown = new("x", "", "Dorfladen", "", "", 0, 0, null);
    private static readonly EuroRate Rate = new(0.9m, new DateOnly(2026, 12, 30), ExchangeRates.Page);
    private static readonly DateTimeOffset At = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-currency-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Purse Mixed(string? chosen = null, params string?[] paid) =>
        Purse.Of(chosen, UiLanguage.SwissGerman, [German, Swiss, Unknown], paid, Rate);

    private static PaidPrice Paid(decimal amount, string? market, string? currency = null) =>
        new("REIS", "Reis", amount, market, At, null, currency);

    private const string List = """
        <gesmes:Envelope xmlns:gesmes="http://www.gesmes.org/xml/2002-08-01" xmlns="http://www.ecb.int/vocabulary/2002-08-01/eurofxref">
          <Cube><Cube time='2026-12-30'><Cube currency='USD' rate='1.1712'/><Cube currency='CHF' rate='0.9251'/></Cube></Cube>
        </gesmes:Envelope>
        """;

    [Theory]
    [InlineData("2,40 \u20ac", "EUR")]
    [InlineData("EUR 2.40", "EUR")]
    [InlineData("CHF 2.40", "CHF")]
    [InlineData("2.40", null)]
    [InlineData("Total CHF 12.00\nEUR 12.90", null)]
    [InlineData("Europa-Park 2.40", null)]
    [InlineData(null, null)]
    public void ATextNamesACurrency_OnlyWhenItIsTheOnlyOne(string? text, string? currency) => Assert.Equal(currency, Currency.In(text));

    [Fact]
    public void OneCurrency_LeavesEverythingAsItWas()
    {
        var purse = Purse.Of(null, UiLanguage.SwissGerman, [Swiss, Unknown], [null, "CHF"], Rate);
        var price = Paid(2.40m, "Migros Demo", "CHF");

        Assert.Equal(("CHF", false), (purse.Own, purse.Mixed));
        Assert.Same(price, purse.Convert(price));
        Assert.Equal("2.40", purse.Text(2.40m, CultureInfo.InvariantCulture, Swiss));
        Assert.True(purse.Counts(Paid(1m, null)));
    }

    [Fact]
    public void WithTwo_APriceIsConverted_AndKeepsWhatWasPaid()
    {
        var purse = Mixed();
        var price = purse.Convert(Paid(2.00m, "Edeka Demo")); // stored before there were currencies

        Assert.Equal((1.80m, "CHF"), (price.Amount, price.Currency));
        Assert.Equal(new Money(2.00m, "EUR"), price.Paid);
        Assert.Equal("2.00\u00a0\u20ac", Purse.PaidText(price, CultureInfo.InvariantCulture));
        Assert.Equal("1.80\u00a0CHF", purse.OwnText(price, CultureInfo.InvariantCulture));
        Assert.Null(purse.OwnText(purse.Convert(Paid(2m, "Migros Demo")), CultureInfo.InvariantCulture));
        Assert.Equal("2.00\u00a0\u20ac", purse.Text(1.80m, CultureInfo.InvariantCulture, German));
    }

    [Fact]
    public void APriceOfUnknownCurrency_StaysVisible_ButDoesNotCount()
    {
        var purse = Mixed();

        Assert.All((PaidPrice[])[Paid(2m, null), Paid(2m, "Dorfladen"), Paid(2m, "gone")], p =>
        {
            Assert.Same(p, purse.Convert(p));
            Assert.False(purse.Counts(p));
        });
        Assert.True(purse.Counts(Paid(2m, null, "EUR")));
    }

    [Fact]
    public void TheOwnCurrency_FollowsTheHome_UnlessChosen()
    {
        Assert.Equal("CHF", Mixed().Own);
        var chosen = Mixed("EUR");
        Assert.Equal(("EUR", 2.00m), (chosen.Own, chosen.Convert(Paid(1.80m, "Migros Demo")).Amount));
        Assert.False(Purse.Of(null, UiLanguage.SwissGerman, [Unknown], [null], Rate).Mixed);
        Assert.True(Purse.Of(null, UiLanguage.SwissGerman, [Swiss], ["EUR"], Rate).Mixed); // one receipt from abroad
    }

    [Fact]
    public void OneShopNameInTwoCountries_SaysNothing()
    {
        var twin = Swiss with { Id = "twin", Name = German.Name };
        var purse = Purse.Of(null, UiLanguage.SwissGerman, [German, twin], [], Rate);

        Assert.Null(purse.CurrencyOf(Paid(2m, German.Name)));
        Assert.Equal("EUR", purse.CurrencyOf(Paid(2m, German.Name, "EUR")));
    }

    [Fact]
    public void ACheaperMarket_IsFoundAcrossTheBorder()
    {
        var purse = Mixed();
        var list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        _ = list.AddOwn("Reis");
        var open = ShoppingList.Merge(list.GetAll());
        IReadOnlyList<MarketSuggestion> For(decimal euros)
        {
            return MarketSuggestions.For(
                open, [Swiss, German], new Dictionary<string, ItemProduct>(),
                ShoppingPriceStore.PerName([purse.Convert(Paid(2.10m, "Migros Demo")), purse.Convert(Paid(euros, "Edeka Demo"))]));
        }

        Assert.Equal(German, Assert.Single(For(2.00m)).Market); // 2.00 euros are 1.80 francs
        Assert.Empty(For(2.20m)); // 1.98: too little to go there
    }

    [Fact]
    public void TheStore_KeepsTheCurrency_AndOnePricePerCountry()
    {
        var path = Path.Combine(_dir, ShoppingPriceStore.FileName);
        var store = new ShoppingPriceStore(path);
        _ = store.Note([("Reis", "2.40"), ("Milch", "1.10 \u20ac")], "Lidl", At, "CHF");
        _ = store.Note([("Reis", "1.99")], "Lidl", At, "EUR");
        _ = store.Note([("Reis", "2.50")], "Lidl", At, "CHF");

        var stored = new ShoppingPriceStore(path).Stored();
        Assert.Equal(
            [("Milch", 1.10m, "EUR"), ("Reis", 1.99m, "EUR"), ("Reis", 2.50m, "CHF")],
            stored.Select(p => (p.Name, p.Amount, p.Currency)).OrderBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Amount));
        Assert.DoesNotContain("\"Paid\"", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ABrokenRateList_IsNoRate()
    {
        var today = new DateOnly(2026, 12, 31);
        Assert.Equal(new EuroRate(0.9251m, new DateOnly(2026, 12, 30), ExchangeRates.Page), ExchangeRates.Parse(List, today));
        Assert.All(
            (string?[])[null, "", "<html>", "<a/>", List.Replace("0.9251", "9.251", StringComparison.Ordinal), List.Replace("0.9251", "", StringComparison.Ordinal), List.Replace("2026-12-30", "2027-12-30", StringComparison.Ordinal)],
            xml => Assert.Null(ExchangeRates.Parse(xml, today)));
    }

    [Fact]
    public void TheNewestRateWins_AndSurvivesARestart()
    {
        var path = Path.Combine(_dir, ExchangeRates.FileName);
        var rates = new ExchangeRates(path);
        var shipped = rates.Franc;
        rates.Keep(shipped with { Euro = 0.95m, On = shipped.On.AddDays(2) });
        rates.Keep(shipped with { Euro = 0.80m, On = shipped.On.AddDays(1) });

        Assert.Equal(0.95m, rates.Franc.Euro);
        Assert.Equal(0.95m, new ExchangeRates(path).Franc.Euro);
        File.WriteAllText(path, "{ broken");
        Assert.Equal(shipped, new ExchangeRates(path).Franc);
    }

    [Fact]
    public async Task TheJob_ReadsTwiceADay_AndTriesAgainAfterAnHour()
    {
        var clock = new Clock { Now = At };
        var rates = new ExchangeRates(Path.Combine(_dir, ExchangeRates.FileName));
        using var bank = new Bank { Answer = null };
        using var job = new ExchangeRateJob(
            new Clients(bank), rates, new ConfigurationBuilder().Build(), new HostingEnvironment { EnvironmentName = Environments.Production },
            clock, NullLogger<ExchangeRateJob>.Instance);

        Assert.False(await job.TryReadAsync(CancellationToken.None));
        bank.Answer = List;
        Assert.False(await job.TryReadAsync(CancellationToken.None)); // too soon
        clock.Now += ExchangeRateJob.RetryAfter;
        Assert.True(await job.TryReadAsync(CancellationToken.None));
        clock.Now += ExchangeRateJob.RetryAfter;
        Assert.False(await job.TryReadAsync(CancellationToken.None));

        Assert.Equal((2, 0.9251m), (bank.Asked, rates.Franc.Euro));
    }

    [Fact]
    public async Task AnAnswerNobodyExpects_NeverStopsTheApp()
    {
        var rates = new ExchangeRates(Path.Combine(_dir, ExchangeRates.FileName));
        using var bank = new Bank { Answer = List, Charset = "no-such-charset" };
        using var job = new ExchangeRateJob(
            new Clients(bank), rates, new ConfigurationBuilder().Build(), new HostingEnvironment { EnvironmentName = Environments.Production },
            new Clock { Now = At }, NullLogger<ExchangeRateJob>.Instance);
        var before = rates.Franc;

        Assert.False(await job.TryReadAsync(CancellationToken.None));
        Assert.Equal((1, before), (bank.Asked, rates.Franc));
        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync();
        using var next = new ExchangeRateJob(
            new Clients(bank), rates, new ConfigurationBuilder().Build(), new HostingEnvironment { EnvironmentName = Environments.Production },
            new Clock { Now = At }, NullLogger<ExchangeRateJob>.Instance);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next.TryReadAsync(stopped.Token));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void UndoOfAReceipt_LeavesTheShopOfTheSameNameAcrossTheBorder()
    {
        using var dir = new TestDataDir("dao-currency-");
        _ = Directory.CreateDirectory(dir);
        var store = new ShoppingPriceStore(Path.Combine(dir, "shopping-prices.json"));
        var at = new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
        _ = store.Note([("Butter", "2.00")], "Lidl", at, Currency.Euro);
        var before = store.HistoryRows.Snapshot();
        _ = store.Note([("Butter", "3.00")], "Lidl", at.AddHours(1), Currency.Franc);

        var change = Assert.Single(store.HistoryRows.Since(before, at));
        Assert.Null(change.Before);
        store.HistoryRows.Store(new Dictionary<string, System.Text.Json.JsonElement?> { [change.Key] = change.Before });

        Assert.Equal((2.00m, Currency.Euro), Assert.Single(store.Stored()) is var left ? (left.Amount, left.Currency) : default);
    }

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class Bank : HttpMessageHandler
    {
        public string? Answer { get; set; }

        /// <summary>What the answer says it is written in.</summary>
        public string Charset { get; init; } = "utf-8";

        public int Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked++;
            cancellationToken.ThrowIfCancellationRequested();
            var answer = new HttpResponseMessage(Answer is null ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK) { Content = new StringContent(Answer ?? "") };
            answer.Content.Headers.ContentType!.CharSet = Charset;
            return Task.FromResult(answer);
        }
    }
}
