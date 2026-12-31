using System.Globalization;
using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Tests;

/// <summary>Bought lines go home by themselves (docs/features/pantry.md point 3).</summary>
public sealed partial class ShoppingEndpointsTests
{
    private static readonly DateOnly TripDay = DateOnly.FromDateTime(DateTime.UtcNow);

    private HistoryEntry? AfterTheTrip() => TripPutAway.Run(Home, DateTimeOffset.UtcNow + TripDone.AllBought, TripDay);

    private void Buy(params string[] names)
    {
        foreach (var name in names)
        {
            Assert.True(_list.AddOwn(name));
            _list.Toggle(ShoppingList.KeyOf(name));
        }
    }

    [Fact]
    public async Task Trip_BoughtLines_GoHomeByThemselves_AndTheUndoIsKept()
    {
        Assert.True(Home.Pantry.Add("Salz", ShoppingDepartments.Other, TripDay));
        Buy("Milch", "Brot");
        Assert.Null(TripPutAway.Run(Home, DateTimeOffset.UtcNow, TripDay));

        var entry = Assert.IsType<HistoryEntry>(AfterTheTrip());

        Assert.Empty(_list.GetAll());
        Assert.Equal(3, Home.Pantry.All().Count);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("2 Sachen jetzt zu Hause", page, StringComparison.Ordinal);

        _ = await UndoAsync(entry.Id, back: ShoppingEndpoints.PagePath);
        Assert.Equal(2, _list.GetAll().Count(e => e.Done));
        _ = Assert.Single(Home.Pantry.All());
        Assert.Null(AfterTheTrip());
    }

    [Fact]
    public void Trip_AHouseholdWithoutAPantry_KeepsItsTickedLines()
    {
        Buy("Milch");

        Assert.Null(AfterTheTrip());
        _ = Assert.Single(_list.GetAll());
    }

    [Fact]
    public async Task Trip_AReceiptReadLater_StillFindsWhatWentHome_AndTicksWhatWasForgotten()
    {
        Assert.True(Home.Pantry.Add("Salz", ShoppingDepartments.Other, TripDay));
        Buy("Milch");
        _ = Assert.IsType<HistoryEntry>(AfterTheTrip());
        Assert.True(_list.AddOwn("Milch"));
        Assert.True(_list.AddOwn("Brot"));

        var read = await PostAsync(ReceiptCheck.PagePath, ReceiptCheck.PagePath, new() { ["_handler"] = "receipt-read", ["Text"] = "MIGROS\nMilch   1.40\nBrot   3.20\n" });
        Assert.Contains("2 Zeilen gelesen, 2 passen", WebUtility.HtmlDecode(await read.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        _ = await SaveAsync("Milch", yesterday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        _ = await SaveAsync("Brot", "");
        Assert.DoesNotContain(_list.GetAll(), e => e.Done);

        _ = await SaveAsync("Brot", yesterday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        Assert.Equal(["Brot"], _list.GetAll().Where(e => e.Done).Select(e => e.Name));
        var habit = Assert.Single(Home.Habits.All(), h => h.Name == "Brot");
        Assert.Equal(yesterday, Assert.Single(habit.Bought).Day);

        var receipt = Home.History.Recent(DateTimeOffset.UtcNow).First(e => e.Source == HistorySource.Receipt);
        _ = await UndoAsync(receipt.Id, back: ShoppingEndpoints.PagePath);
        Assert.DoesNotContain(_list.GetAll(), e => e.Done);
        Assert.DoesNotContain(Home.Habits.All(), h => h.Name == "Brot" && h.Bought.Count > 0);
    }

    private Task<HttpResponseMessage> SaveAsync(string name, string date) => PostAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path,
        new() { ["name"] = name, ["price"] = "3.20", ["date"] = date, [ReceiptCheck.Marker] = "1" });
}
