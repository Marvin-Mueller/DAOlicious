using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>The freezer in the week plan (wish 24c): put a batch in, plan a frozen dish, take it out.</summary>
public sealed partial class MealPlanEndpointsTests
{
    [Fact]
    public async Task Freezer_PutIn_MovesTheBatchPortionsOnce()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var batch = Assert.Single(_plan.GetAll());
        _ = await SaveBatchAsync(batch.Id, _today, 3);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(_today)}", UriKind.Relative)));
        Assert.Contains("3 Portionen in den Tiefkühler", page, StringComparison.Ordinal);

        Dictionary<string, string> Fields()
        {
            return new() { ["id"] = batch.Id, [MealPlanEndpoints.WeekParam] = Iso(_today) };
        }

        var resp = await PostAsync("/woche", FreezerEndpoints.PutInPath, Fields());
        _ = await PostAsync("/woche", FreezerEndpoints.PutInPath, Fields());

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(3, Freezer.PortionsOf(_pantry.All(), "gratin"));
        Assert.True(Assert.Single(_plan.GetAll()).FreezerDone);
        var home = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/einkauf/zuhause", UriKind.Relative)));
        Assert.Contains("3 Portionen", home, StringComparison.Ordinal);
        Assert.Contains("eingefroren heute", home, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Freezer_PutIn_RefusesAFutureBatch()
    {
        var later = _today.AddDays(2);
        _ = _plan.Add(later, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var batch = Assert.Single(_plan.GetAll());
        _ = await SaveBatchAsync(batch.Id, later, 2);

        _ = await PostAsync("/woche", FreezerEndpoints.PutInPath, new() { ["id"] = batch.Id });

        Assert.Empty(_pantry.All());
    }

    [Fact]
    public async Task Freezer_PlanFromTheFreezer_BuysNothing_AndTakesPortionsOut()
    {
        _ = _pantry.PutInFreezer("gratin", "Kartoffelgratin", 3, _today.AddDays(-5));
        _ = await _client.GetAsync(new Uri($"/woche/waehlen?tag={Iso(_today)}&mahlzeit=Dinner", UriKind.Relative));

        var list = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/", UriKind.Relative)));
        Assert.Contains("Im Tiefkühler", list, StringComparison.Ordinal);
        Assert.Contains("Kartoffelgratin aus dem Tiefkühler planen", list, StringComparison.Ordinal);

        var resp = await PostAsync("/", FreezerEndpoints.PlanPath, new() { ["recipeId"] = "gratin" });

        Assert.Equal(MealPlanEndpoints.WeekUrl(_today), resp.Headers.Location?.OriginalString);
        var meal = Assert.Single(_plan.GetAll());
        Assert.True(meal.FromFreezer);
        _ = await PostAsync("/woche", "/woche/einkauf", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });
        Assert.Empty(_list.GetAll());

        var week = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(_today)}", UriKind.Relative)));
        Assert.Contains("Aus dem Tiefkühler: Nichts zu kochen oder einzukaufen.", week, StringComparison.Ordinal);

        _ = await PostAsync("/woche", FreezerEndpoints.TakeOutPath, new() { ["id"] = meal.Id });
        _ = await PostAsync("/woche", FreezerEndpoints.TakeOutPath, new() { ["id"] = meal.Id });

        // Without a choice the whole household eats (Marvin and Robin): two portions out, once.
        Assert.Equal(1, Freezer.PortionsOf(_pantry.All(), "gratin"));
        Assert.True(Assert.Single(_plan.GetAll()).FreezerDone);
    }

    [Fact]
    public async Task Freezer_PlanWithoutPickedDay_OrEmptyFreezer_PlansNothing()
    {
        _ = _pantry.PutInFreezer("gratin", "Kartoffelgratin", 1, _today);

        _ = await PostAsync("/", FreezerEndpoints.PlanPath, new() { ["recipeId"] = "gratin" });
        _ = await _client.GetAsync(new Uri($"/woche/waehlen?tag={Iso(_today)}&mahlzeit=Dinner", UriKind.Relative));
        _ = await PostAsync("/", FreezerEndpoints.PlanPath, new() { ["recipeId"] = "curry" });

        Assert.Empty(_plan.GetAll());
    }
}
