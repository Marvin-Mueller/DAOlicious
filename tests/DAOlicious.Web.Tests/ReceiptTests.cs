using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Tests;

/// <summary>Prices from a receipt's text (ADR 0030): reading, matching to the list, the check step.</summary>
public sealed class ReceiptTests
{
    /// <summary>Shaped like the text of a digital supermarket receipt (made up, no real purchase).</summary>
    private const string Migros = """
        MIGROS
        Genossenschaft Migros Zürich
        Filiale Limmatplatz
        Artikel                Menge  Preis   Total
        M-Budget Vollmilch UHT 1l   2   1.40   2.80 A
        Bio Rüebli 1kg                       2.95 A
        Aktion Rüebli                       -0.50
        Laktosefreier Joghurt Nature         0.95 A
        Depot Flasche                        0.30 A
        Tragtasche                           0.50 B
        Total CHF                            7.00
        Cumulus-Nummer ****1234
        TWINT                                7.00
        MWST  A 2.6%   6.20   0.16
        08.12.2026 17:42  Kasse 4  Bon 1234
        """;

    [Fact]
    public void Read_TakesItemLines_NetsDiscounts_SkipsTotalsPaymentDepositAndBags()
    {
        var reading = ReceiptText.Read(Migros);

        Assert.Equal("migros", reading.Chain);
        Assert.Equal(new DateOnly(2026, 12, 8), reading.Date);
        Assert.Equal(
            [
                new ReceiptLine("M-Budget Vollmilch UHT 1l", 2.80m, new PackSize(2000m, PackSize.Millilitres)),
                new ReceiptLine("Bio Rüebli 1kg", 2.45m, new PackSize(1000m, PackSize.Grams)),
                new ReceiptLine("Laktosefreier Joghurt Nature", 0.95m),
            ],
            reading.Lines);
    }

    [Fact]
    public void Read_DepositEmptiesAndVouchers_AreNeverNettedIntoTheItemAbove()
    {
        var reading = ReceiptText.Read("""
            Joghurt Nature 2.49
            Leergut -0,75
            Milch 1.65
            Pfand -0.25
            Brot 3.20
            Depot -0.50
            Reis 2.00
            Gutschein -5.00
            """);

        Assert.Equal(
            [new ReceiptLine("Joghurt Nature", 2.49m), new ReceiptLine("Milch", 1.65m), new ReceiptLine("Brot", 3.20m), new ReceiptLine("Reis", 2.00m)],
            reading.Lines);
    }

    [Fact]
    public void Read_ADiscountBelowASkippedRow_IsNotTakenOffAnEarlierItem()
    {
        var reading = ReceiptText.Read("""
            Joghurt Nature 2.49
            Depot Flasche 0.30
            Rabatt -0.50
            """);

        Assert.Equal([new ReceiptLine("Joghurt Nature", 2.49m)], reading.Lines);
    }

    [Fact]
    public void Read_TakesTheChainFromTheHeaderOnly()
    {
        var reading = ReceiptText.Read("""
            Hofladen am Bach
            Äpfel 3.40
            MWST Satz Netto Steuer Brutto
            A 2.6% 3.31 0.09 3.40
            """);

        Assert.Null(reading.Chain);
    }

    [Fact]
    public void Read_WeighedAndQuantityRows_BelongToTheNameAbove()
    {
        var reading = ReceiptText.Read("""
            COOP
            Bananen
            0.512 kg x 2.90 1.48 A
            Eier Freiland
            2 Stk x 1,19
            Reis 2.00
            3 x 1.00
            """);

        Assert.Equal(
            [new ReceiptLine("Bananen", 1.48m, new PackSize(512m, PackSize.Grams)), new ReceiptLine("Eier Freiland", 2.38m), new ReceiptLine("Reis", 2.00m)],
            reading.Lines);
    }

    [Fact]
    public void Read_PrefersTheDateNextToATime()
    {
        var reading = ReceiptText.Read("""
            Coupon gültig bis 15.11.2026
            Milch 1.65
            08.12.2026 17:42 Kasse 4
            """);

        Assert.Equal(new DateOnly(2026, 12, 8), reading.Date);
    }

    [Fact]
    public void Read_SkipsOverlongRows()
    {
        var reading = ReceiptText.Read(string.Concat(Enumerable.Repeat("Milch 1 ", 500)) + "1.65\nBrot 3.20");

        Assert.Equal([new ReceiptLine("Brot", 3.20m)], reading.Lines);
    }

    [Theory]
    [InlineData("Reis Basmati 1kg 3.20", "Reis Basmati 1kg", "3.20")]
    [InlineData("Reis Basmati 1kg 3,20 1", "Reis Basmati 1kg", "3.20")]
    [InlineData("Eier Freiland 6 Stk. 4.50 *", "Eier Freiland 6 Stk", "4.50")]
    [InlineData("Brot 2.–", "Brot", "2.00")]
    [InlineData("Rabatt 0.50-", "Rabatt", "-0.50")]
    public void ItemOf_ReadsNameAndLineTotal(string row, string name, string amount)
    {
        var item = ReceiptText.ItemOf(row);

        Assert.NotNull(item);
        Assert.Equal(name, item.Name);
        Assert.Equal(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), item.Amount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Vielen Dank für Ihren Einkauf")]
    [InlineData("08.12.2026 17:42")]
    [InlineData("Brot 0.00")]
    public void ItemOf_RowsWithoutAPrice_AreNoItems(string row) => Assert.Null(ReceiptText.ItemOf(row));

    [Fact]
    public void Read_EmptyOrHugeText_IsSafe()
    {
        Assert.Empty(ReceiptText.Read(null).Lines);
        var huge = string.Concat(Enumerable.Repeat("Apfel 1.00\n", 5_000));
        Assert.Equal(ReceiptText.MaxLines, ReceiptText.Read(huge).Lines.Count);
    }

    [Theory]
    [InlineData("Datum: 8.12.26", 2026, 12, 8)]
    [InlineData("2026-12-08T17:42", 2026, 12, 8)]
    public void DateOf_ReadsDottedAndIsoDates(string row, int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), ReceiptText.DateOf(row));

    [Fact]
    public void DateOf_ImpossibleDate_IsNull() => Assert.Null(ReceiptText.DateOf("31.02.2026"));

    [Fact]
    public void Match_FindsCompoundsAndUmlauts_EachLineOnce_MostConstrainedFirst()
    {
        List<ReceiptLine> lines =
        [
            new("M-Budget Vollmilch UHT 1l", 2.80m),
            new("RUEBLI BIO", 2.45m),
            new("Milch Drink", 1.20m),
            new("Schoggi", 1.50m),
            new("Rahmquark", 2.10m),
        ];

        var (byItem, unmatched) = ReceiptMatch.Match(["Milch", "Rüebli", "Vollmilch", "Ei", "Rahm"], lines);

        Assert.Equal(1.20m, byItem["Milch"].Amount); // "Vollmilch" has only one line, so "Milch" takes the other
        Assert.Equal(2.80m, byItem["Vollmilch"].Amount);
        Assert.Equal(2.45m, byItem["Rüebli"].Amount);
        Assert.False(byItem.ContainsKey("Ei")); // too short to match anything safely
        Assert.Equal(2.10m, byItem["Rahm"].Amount); // only as a compound start, in the second pass
        Assert.Equal([new ReceiptLine("Schoggi", 1.50m)], unmatched);
    }

    [Theory]
    [InlineData("Milch", "Hafermilch")]
    [InlineData("Hafermilch", "Milch")]
    public void Match_TheOnlyLine_BelongsToTheItemThatNamesIt(string first, string second)
    {
        var (byItem, _) = ReceiptMatch.Match([first, second], [new ReceiptLine("HAFERMILCH 1L", 2.20m)]);

        Assert.Equal("Hafermilch", Assert.Single(byItem).Key);
    }

    [Fact]
    public void Items_TickedOffLinesFirst_ElseTheWholeList()
    {
        var open = Line("Reis", done: false);
        var done = Line("Milch", done: true);

        Assert.Equal([done], ReceiptCheck.Items([open, done]));
        Assert.Equal([open], ReceiptCheck.Items([open]));
    }

    [Fact]
    public void Preselect_TripMarket_UnlessTheReceiptNamesAnotherChain()
    {
        var migros = Market("node/1", "migros");
        var coop = Market("way/2", "coop");

        Assert.Equal(migros, ReceiptCheck.Preselect([migros, coop], migros, null));
        Assert.Equal(migros, ReceiptCheck.Preselect([migros, coop], migros, "migros"));
        Assert.Equal(coop, ReceiptCheck.Preselect([migros, coop], migros, "coop"));
        Assert.Null(ReceiptCheck.Preselect([migros], null, "lidl"));
        Assert.Null(ReceiptCheck.Preselect([migros, coop], null, null));

        var trips = new Dictionary<string, int> { [coop.Id] = MarketTrip.UsualTrips };
        Assert.Equal(coop, ReceiptCheck.Preselect([migros, coop], null, null, trips));
        Assert.Equal(migros, ReceiptCheck.Preselect([migros, coop], migros, null, trips));
        Assert.Equal(migros, ReceiptCheck.Preselect([migros, coop], null, "migros", trips));
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01T12:00:00+00:00")]
    [InlineData("2026-12-08", "2026-12-08T10:00:00+00:00")] // today: now
    [InlineData("2026-12-09", "2026-12-08T10:00:00+00:00")] // future: now
    [InlineData("2024-01-01", "2026-12-08T10:00:00+00:00")] // too old: now
    [InlineData("gestern", "2026-12-08T10:00:00+00:00")]
    public void At_NoonOfAPastDate_ElseNow(string date, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), ReceiptCheck.At(date, now));
    }

    private static ShoppingLine Line(string name, bool done) =>
        new(name.ToUpperInvariant(), name, "", [], [], NoSubstituteKnown: false, [], done);

    private static Market Market(string id, string chain) =>
        new(id, chain, $"{chain} {id}", "", "", 47.38, 8.54, null);
}
