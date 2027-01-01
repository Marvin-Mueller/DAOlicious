using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Tests;

/// <summary>Export slips without the web: which receipt earns one, how long it lasts, what is kept.</summary>
public sealed class ExportSlipTests : IDisposable
{
    private static readonly Market German = new("node/1", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("node/2", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly DateOnly Day = new(2026, 12, 31);
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-slips-").FullName;
    private readonly ExportSlipStore _store;

    public ExportSlipTests()
    {
        _store = new ExportSlipStore(new HouseholdFolder(_dir));
    }

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData("50.00", false)] // the limit itself is not enough
    [InlineData("50.01", true)]
    public void OnlyAReceiptAboveTheLimit_EarnsASlip(string total, bool earns) =>
        Assert.Equal(earns, ExportSlip.Of(German, Day, decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture), "CH")!.Earns);

    [Fact]
    public void NoSlip_AtHome_WithoutAHome_OrWithoutAMarket()
    {
        Assert.Null(ExportSlip.Of(Swiss, Day, 90, "CH"));
        Assert.Null(ExportSlip.Of(German, Day, 90, null));
        Assert.Null(ExportSlip.Of(German, Day, 90, "DE"));
        Assert.Null(ExportSlip.Of(null, Day, 90, "CH"));
    }

    [Theory]
    [InlineData("2026-12-01", "2027-03-31")]
    [InlineData("2026-12-31", "2027-03-31")]
    [InlineData("2026-11-15", "2027-02-28")]
    public void TheGoodsMustLeave_ByTheEndOfTheThirdMonthAfter(string bought, string last)
    {
        var rule = Assert.IsType<ExportSlipRule>(ExportSlip.RuleOf("DE", "CH"));
        Assert.Equal(DateOnly.Parse(last, System.Globalization.CultureInfo.InvariantCulture), rule.LastDay(DateOnly.Parse(bought, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(7.00m, rule.Refund(107m));
    }

    [Fact]
    public void TheSameReceiptTwice_IsOneSlip()
    {
        var first = _store.Add(ExportSlip.Of(German, Day, 62.35m, "CH")!);
        Assert.Equal(first, _store.Add(ExportSlip.Of(German, Day, 62.35m, "CH")!));
        _ = Assert.Single(_store.All());
    }

    [Fact]
    public void ACorrectedTotal_ReplacesTheOneOfTheSameReceipt()
    {
        static ExportSlip At(string? time, decimal total)
        {
            return ExportSlip.Of(German, Day, total, "CH")! with { Time = time };
        }

        var id = _store.Add(At("10:15", 20m)).Id;
        Assert.Equal((id, 62m, true), (_store.Add(At("10:15", 62m)).Id, _store.All()[0].Amount, _store.All()[0].Earns));
        _ = _store.Add(At("11:40", 62m)); // another receipt that happens to cost the same
        Assert.Equal(2, _store.All().Count);

        // Read again: what that reading ticked is covered as well.
        Assert.Equal((id, Now), (_store.Add(At("10:15", 62m) with { SavedAt = Now }).Id, _store.All().Single(s => s.Id == id).SavedAt));
        _store.Stamp(id, true, Now);
        Assert.NotEqual(id, _store.Add(At("10:15", 55m)).Id); // split at the till: the stamped one stays as it is
        Assert.Equal(62m, _store.All().Single(s => s.Id == id).Amount);
    }

    [Fact]
    public void ATimeReadLater_IsAddedToTheSameReceipt()
    {
        var id = _store.Add(ExportSlip.Of(German, Day, 62m, "CH")!).Id;
        var again = _store.Add(ExportSlip.Of(German, Day, 62m, "CH")! with { Time = "10:15" });
        Assert.Equal((id, "10:15"), (again.Id, again.Time));
    }

    [Fact]
    public void EachStep_CanBeTakenBack_AndRedeemedMeansStamped()
    {
        var id = _store.Add(ExportSlip.Of(German, Day, 62.35m, "CH")!).Id;
        _store.Redeem(id, true, Now);
        Assert.Equal((Now, Now), (_store.All()[0].StampedAt, _store.All()[0].RedeemedAt));
        _store.Redeem(id, false, Now);
        Assert.True(_store.All()[0].Waits);
        _store.Stamp(id, false, Now);
        Assert.Null(_store.All()[0].StampedAt);
        _store.Remove(id);
        Assert.False(_store.All()[0].Earns); // what was paid still counts that day
        _ = _store.Add(ExportSlip.Of(German, Day.AddDays(3), 20m, "CH")!);
        Assert.Equal([20m], _store.All().Select(s => s.Amount));
    }

    [Fact]
    public void SlipsOfAnotherShop_AreNotRedeemedWithThisReceipt()
    {
        var id = _store.Add(ExportSlip.Of(German, Day, 62.35m, "CH")!).Id;
        _store.Redeem("node/9", [id], Day.AddDays(1), Now);
        _store.Redeem(German.Id, [id], Day, Now); // not with its own receipt
        Assert.Null(_store.All()[0].RedeemedAt);
        _store.Redeem(German.Id, [id], Day.AddDays(1), Now);
        _ = Assert.NotNull(_store.All()[0].RedeemedAt);
    }

    [Theory]
    [InlineData("Milch 1,19 A\nKäse 3,00 A\nSUMME EUR 54,19\nMwSt 7% 3,54", "54.19")]
    [InlineData("Milch 1,19 A\nZwischensumme 1,19\nzu zahlen 61,20", "61.20")]
    [InlineData("Milch 1,19 A\nSumme Rabatt 2,00\nTotal 51,00\nTotal MwSt 3,00", "51.00")]
    [InlineData("Milch 1,19 A\nSUMME 61,20 €", "61.20")]
    [InlineData("Milch 1,19 A\nzu zahlen 61,20 EUR", "61.20")]
    [InlineData("Milch 1,19 A\nKäse 3,00 A", "4.19")]
    public void TheTotal_IsThePrintedOne_ElseTheSumOfTheLines(string text, string total)
    {
        var reading = ReceiptText.Read(text);
        Assert.Equal(decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture), reading.Total);
        Assert.DoesNotContain(reading.Lines, l => l.Name.Contains("zahlen", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TheTimeBesideTheDate_IsRead() =>
        Assert.Equal(("10:15", null), (ReceiptText.Read("31.12.2026 10:15\nMilch 1,19 A").Time, ReceiptText.Read("31.12.2026\nMilch 1,19 A").Time));

    [Fact]
    public void TheCoolBag_IsOnlyForWhatMustStayCold_AndATripStartsWithNothingPacked()
    {
        var trips = new BorderTripStore(new HouseholdFolder(_dir));
        var list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _ = list.AddOwn("Nudeln", department: "pantry");
        Assert.DoesNotContain(TakeAlong.CoolBag, TakeAlong.For(list.GetAll()));
        _ = list.AddOwn("Hackfleisch", department: "meat-fish");
        Assert.Contains(TakeAlong.CoolBag, TakeAlong.For(list.GetAll()));

        trips.Pack(TakeAlong.Id, true, null, Now);
        trips.Pack("anything", true, null, Now);
        Assert.Equal([TakeAlong.Id], TakeAlong.Packed(trips.Get(), Now.AddHours(-1)));
        Assert.Empty(TakeAlong.Packed(trips.Get(), Now.AddHours(1)));
        trips.Pack(TakeAlong.Slips, true, Now.AddHours(1), Now.AddHours(2));
        Assert.Equal([TakeAlong.Slips], TakeAlong.Packed(trips.Get(), Now.AddHours(1)));
    }

    [Fact]
    public void ATick_CountsSinceTheTripBegan_ButNeverLongerThanTheEveningBefore()
    {
        Assert.Equal(Now.AddHours(-20), TakeAlong.Since(Now.AddHours(-2), Now));
        Assert.Equal(Now.AddHours(-36), TakeAlong.Since(Now.AddDays(-30), Now));
        Assert.Equal(Now.AddHours(-36), TakeAlong.Since(null, Now));
    }

    [Fact]
    public void ASlipRemovedByHand_DoesNotKeepOthersFromComingBack()
    {
        var home = new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);
        ExportSlip first = ExportSlip.Of(German, Day, 62.35m, "CH")!, second = ExportSlip.Of(German, Day, 80m, "CH")!;
        var entry = home.Record(HistorySource.Receipt, Now, () =>
        {
            _ = home.ExportSlips.Add(first);
            _ = home.ExportSlips.Add(second);
        })!;
        _ = home.Move(entry.Id, Now.AddMinutes(1));
        Assert.Empty(home.ExportSlips.All());
        _ = home.ExportSlips.Add(first); // back by another way, so this row stays as it is
        _ = home.Move(entry.Id, Now.AddMinutes(2), undo: false);
        Assert.Equal(2, home.ExportSlips.All().Count);
    }
}
