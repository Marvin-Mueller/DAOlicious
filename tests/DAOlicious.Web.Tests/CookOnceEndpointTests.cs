using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Cook once, eat twice: marking leftovers in the week plan and buying them once.</summary>
public sealed partial class MealPlanEndpointsTests
{
    private Task<HttpResponseMessage> MarkLeftoversAsync(string id, DateOnly day, bool on = true) =>
        PostAsync($"/woche?ab={Iso(day)}", "/woche/reste", new() { ["id"] = id, ["reste"] = on ? "1" : "0", [MealPlanEndpoints.WeekParam] = Iso(day) });

    [Fact]
    public async Task Leftovers_ToggleOnTheSecondDay_ShowsBothHints()
    {
        var tomorrow = _today.AddDays(1);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = _plan.Add(tomorrow, MealSlot.Lunch, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var second = Assert.Single(_plan.GetAll(), m => m.Day == tomorrow);

        var before = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(tomorrow)}", UriKind.Relative)));
        Assert.Contains("Als Reste planen", before, StringComparison.Ordinal);

        var resp = await MarkLeftoversAsync(second.Id, tomorrow);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.True(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Leftovers);
        var after = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(tomorrow)}", UriKind.Relative)));
        Assert.Contains("Doch frisch kochen", after, StringComparison.Ordinal);
        Assert.Contains("Gekocht wird am Vortag: Dafür kaufst du nichts ein.", after, StringComparison.Ordinal);
        var cookingWeek = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(_today)}", UriKind.Relative)));
        Assert.Contains("Koch gleich 2 Portionen, der Rest ist für morgen.", cookingWeek, StringComparison.Ordinal);

        _ = await MarkLeftoversAsync(second.Id, tomorrow, on: false);
        Assert.False(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Leftovers);
    }

    [Fact]
    public async Task Leftovers_WeekToShopping_CooksOnceForBothParties()
    {
        var tomorrow = _today.AddDays(1);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        _ = _plan.Add(tomorrow, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = await MarkLeftoversAsync(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Id, tomorrow);

        _ = await PostAsync("/woche", "/woche/einkauf", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });

        // One pot for Marvin and Robin: lactose-free cream for both meals, potatoes for two meals.
        var lines = ShoppingList.Merge(_list.GetAll());
        Assert.Contains(lines, l => l.Name == "Kartoffeln" && l.Quantity == "1600 g");
        Assert.Contains(lines, l => l.Name == "Laktosefreie Sahne" && l.Quantity == "400 ml");
        Assert.DoesNotContain(lines, l => l.Name == "Sahne");
    }

    [Fact]
    public async Task Leftovers_CookingDayPast_NothingIsBoughtAgain()
    {
        var yesterday = _today.AddDays(-1);
        _ = _plan.Add(yesterday, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        _plan.SetLeftovers(Assert.Single(_plan.GetAll(), m => m.Day == _today).Id, true, _today);

        _ = await PostAsync("/woche", "/woche/einkauf", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });

        Assert.Empty(_list.GetAll());
    }
}

/// <summary>The leftovers mark in the JSON week plan.</summary>
public sealed class MealPlanLeftoversStoreTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-plan-rest-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void SetLeftovers_Persists_AndOlderFilesReadAsCookedFresh()
    {
        var store = new MealPlanStore(new HouseholdFolder(_dir));
        _ = store.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "alle", Today);
        _ = store.Add(Today.AddDays(1), MealSlot.Dinner, "gratin", "Gratin", "alle", Today);
        Assert.All(store.GetAll(), m => Assert.False(m.Leftovers));

        var second = store.GetAll()[1];
        store.SetLeftovers(second.Id, true, Today);
        store.SetLeftovers("unknown", true, Today);

        var reread = new MealPlanStore(new HouseholdFolder(_dir)).GetAll();
        Assert.Equal([false, true], reread.Select(m => m.Leftovers));
    }
}
