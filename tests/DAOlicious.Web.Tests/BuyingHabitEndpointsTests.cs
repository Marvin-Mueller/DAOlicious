using System.Globalization;
using DAOlicious.Data;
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
