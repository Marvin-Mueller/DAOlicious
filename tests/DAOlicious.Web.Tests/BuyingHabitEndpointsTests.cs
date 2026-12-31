using System.Globalization;
using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Tests;

/// <summary>What the list's own forms teach about regular purchases.</summary>
public sealed partial class ShoppingEndpointsTests
{
    [Fact]
    public async Task SavedReceipt_NotesItsPaidItemsAsBought_OnItsDay()
    {
        _ = _list.AddOwn("Hafermilch");
        _ = _list.AddOwn("Reis");
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5);

        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path, new()
        {
            [ReceiptCheck.Marker] = "",
            ["name"] = "Hafermilch",
            ["price"] = "2.40",
            ["date"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });

        var habit = Assert.Single(_habits.All());
        Assert.Equal(ShoppingList.KeyOf("Hafermilch"), habit.Key);
        Assert.Equal(new Purchase(day, Own: true), Assert.Single(habit.Bought));

        _ = await UndoAsync(Newest.Id);
        Assert.Empty(Assert.Single(_habits.All()).Bought);
        _ = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath);
        Assert.Equal(new Purchase(day, Own: true), Assert.Single(Assert.Single(_habits.All()).Bought));
    }

    [Fact]
    public async Task ReceiptUndone_IsNoPurchaseToLearnTheProductFrom()
    {
        await SaveMilkReceiptAsync(9);
        await SaveMilkReceiptAsync(6);
        Assert.True(ShoppingProductStore.For(Home.Products.All(), "Milch")?.Learned);

        _ = await UndoAsync(Newest.Id);
        Assert.Empty(Home.Products.All());

        // The first receipt still counts, the one taken back does not.
        await SaveMilkReceiptAsync(3);
        Assert.True(ShoppingProductStore.For(Home.Products.All(), "Milch")?.Learned);
        _ = await UndoAsync(Newest.Id);
        _ = await UndoAsync(Home.History.Recent(DateTimeOffset.UtcNow).Single(e => !e.IsUndone).Id);
        await SaveMilkReceiptAsync(2);
        Assert.Empty(Home.Products.All());
    }

    [Fact]
    public async Task ReceiptUndone_CanBePutBack_AlthoughTheAppLearnedMoreSince()
    {
        await SaveMilkReceiptAsync(5);
        var receipt = Newest.Id;
        _ = await UndoAsync(receipt);
        LearnMilkAgain();

        Assert.DoesNotContain("Bleibt:", await HistoryAsync(), StringComparison.Ordinal);
        _ = await UndoAsync(receipt, HistoryEndpoints.RedoPath);
        _ = Assert.Single(Home.Prices.All());
    }

    [Fact]
    public async Task ReceiptUndone_NamesNothingAsKept_ThatNobodySees()
    {
        await SaveMilkReceiptAsync(5);
        LearnMilkAgain();
        _ = await UndoAsync(Newest.Id);

        Assert.Empty(Home.Prices.All());
        Assert.DoesNotContain("Bleibt:", await HistoryAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReceiptWhosePriceChangedSince_OffersNoUndo_ForWhatNobodySees()
    {
        await SaveMilkReceiptAsync(5);
        var receipt = Newest.Id;
        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path, new() { ["name"] = "Milch", ["price"] = "1.95" });

        Assert.Contains("Seither ge\u00e4ndert", await HistoryAsync(), StringComparison.Ordinal);
        _ = await UndoAsync(receipt);
        Assert.False(Home.History.Recent(DateTimeOffset.UtcNow).Single(e => e.Id == receipt).IsUndone);
    }

    private async Task<string> HistoryAsync() =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/history", UriKind.Relative)));

    /// <summary>What a scanned tick teaches: the learned row is another one than the receipt left.</summary>
    private void LearnMilkAgain() =>
        _ = Home.Bought.Note("Milch", "Bergmilch", market: null, DateOnly.FromDateTime(DateTime.UtcNow), DateTimeOffset.UtcNow);

    private async Task SaveMilkReceiptAsync(int daysAgo) =>
        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path, new()
        {
            [ReceiptCheck.Marker] = "1",
            ["date"] = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-daysAgo).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["name"] = "Milch",
            ["price"] = "1.65",
            ["line"] = "Vollmilch UHT 1l",
        });

    [Fact]
    public async Task ReceiptUndone_AfterTheItemWasBoughtAgain_TakesOnlyItsOwnDay()
    {
        _ = _list.AddOwn("Hafermilch");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path, new()
        {
            [ReceiptCheck.Marker] = "",
            ["name"] = "Hafermilch",
            ["price"] = "2.40",
            ["date"] = today.AddDays(-5).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });
        var receipt = Newest.Id;
        _ = await PostAsync(ShoppingEndpoints.PagePath, "/shopping/tick", new() { ["key"] = ShoppingList.KeyOf("Hafermilch") });
        Assert.Equal(2, Assert.Single(_habits.All()).Bought.Count);

        _ = await UndoAsync(receipt);

        Assert.Equal(today, Assert.Single(Assert.Single(_habits.All()).Bought).Day);
    }

    [Fact]
    public async Task LineThatCameByItself_UndoneInTheHistory_StaysAway_UntilPutBack()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var key = ShoppingList.KeyOf("Hafermilch");
        _ = Home.Habits.Buy(Enumerable.Range(1, 4).Select(week => new BoughtItem(key, "Hafermilch", "dairy", Own: true, today.AddDays(-7 * (5 - week)))));
        _ = Assert.Single(Home.ShoppingList.GetAll());

        _ = await UndoAsync(Newest.Id);
        Assert.Empty(Home.ShoppingList.GetAll());
        Assert.Equal(1, Assert.Single(Home.Habits.All()).Declined);

        _ = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath);
        _ = Assert.Single(Home.ShoppingList.GetAll());
        Assert.Equal(0, Assert.Single(Home.Habits.All()).Declined);
    }

    [Theory]
    [InlineData("gestern")]
    [InlineData("2020-01-01")]
    [InlineData("2099-01-01")]
    public async Task ReceiptWithoutAUsableDate_IsNoPurchase(string date)
    {
        _ = _list.AddOwn("Hafermilch");

        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path, new()
        {
            [ReceiptCheck.Marker] = "",
            ["name"] = "Hafermilch",
            ["price"] = "2.40",
            ["date"] = date,
        });

        Assert.Empty(_habits.All());
    }

    [Fact]
    public async Task PricesNotedByHand_AreNoPurchase_TheTickIs()
    {
        _ = _list.AddOwn("Reis");
        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path, new() { ["name"] = "Reis", ["price"] = "2.40" });
        Assert.Empty(_habits.All());

        _ = await PostAsync(ShoppingEndpoints.PagePath, "/shopping/tick", new() { ["key"] = ShoppingList.KeyOf("Reis") });
        _ = Assert.Single(Assert.Single(_habits.All()).Bought);
    }
}
