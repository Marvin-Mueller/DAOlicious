using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>The freezer in the week plan: put a batch in, plan a frozen dish, take it out.</summary>
public sealed partial class MealPlanEndpointsTests
{
    [Fact]
    public async Task Freezer_PutIn_MovesTheBatchPortionsOnce()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var batch = Assert.Single(_plan.GetAll());
        _ = await SaveBatchAsync(batch.Id, _today, 3);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week?from={Iso(_today)}", UriKind.Relative)));
        Assert.Contains("3 Portionen in den Tiefkühler", page, StringComparison.Ordinal);

        Dictionary<string, string> Fields()
        {
            return new() { ["id"] = batch.Id, [MealPlanEndpoints.WeekParam] = Iso(_today) };
        }

        var resp = await PostAsync("/week", FreezerEndpoints.PutInPath, Fields());
        _ = await PostAsync("/week", FreezerEndpoints.PutInPath, Fields());

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(3, Freezer.PortionsOf(_pantry.All(), "gratin"));
        Assert.True(Assert.Single(_plan.GetAll()).FreezerDone);
        var home = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/shopping/pantry", UriKind.Relative)));
        Assert.Contains("3 Portionen", home, StringComparison.Ordinal);
        Assert.Contains("eingefroren heute", home, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Freezer_StepLeftOnAPastDay_KeepsThePastFoldOpen()
    {
        // On a Monday yesterday belongs to last week: no fold this week.
        var yesterday = _today.AddDays(-1);
        if (MealPlan.WeekStart(yesterday) != MealPlan.WeekStart(_today))
        {
            return;
        }

        static bool FoldOpen(string page)
        {
            return FoldPattern().Match(page) is { Success: true } fold && fold.Value.Contains(" open", StringComparison.Ordinal);
        }

        var before = await _client.GetStringAsync(new Uri($"/week?from={Iso(_today)}", UriKind.Relative));
        Assert.False(FoldOpen(before));

        _ = _plan.Add(yesterday, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today, fromFreezer: true);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week?from={Iso(_today)}", UriKind.Relative)));
        Assert.True(FoldOpen(page));
        Assert.Contains("Kartoffelgratin: aus dem Tiefkühler genommen", page, StringComparison.Ordinal);
    }

    [System.Text.RegularExpressions.GeneratedRegex("<details[^>]*data-testid=\"plan-past\"[^>]*>")]
    private static partial System.Text.RegularExpressions.Regex FoldPattern();

    [Fact]
    public async Task Freezer_PutIn_RefusesAFutureBatch()
    {
        var later = _today.AddDays(2);
        _ = _plan.Add(later, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var batch = Assert.Single(_plan.GetAll());
        _ = await SaveBatchAsync(batch.Id, later, 2);

        _ = await PostAsync("/week", FreezerEndpoints.PutInPath, new() { ["id"] = batch.Id });

        Assert.Empty(_pantry.All());
    }

    [Fact]
    public async Task Freezer_PlanFromTheFreezer_BuysNothing_AndTakesPortionsOut()
    {
        _ = _pantry.PutInFreezer("gratin", "Kartoffelgratin", 3, _today.AddDays(-5));
        _ = await _client.GetAsync(new Uri($"/week/choose?day={Iso(_today)}&meal=Dinner", UriKind.Relative));

        var list = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/recipes", UriKind.Relative)));
        Assert.Contains("Im Tiefkühler", list, StringComparison.Ordinal);
        Assert.Contains("Kartoffelgratin aus dem Tiefkühler planen", list, StringComparison.Ordinal);

        var resp = await PostAsync("/recipes", FreezerEndpoints.PlanPath, new() { ["recipeId"] = "gratin" });

        Assert.Equal(MealPlanEndpoints.WeekUrl(_today), resp.Headers.Location?.OriginalString);
        var meal = Assert.Single(_plan.GetAll());
        Assert.True(meal.FromFreezer);
        _ = await PostAsync("/week", "/week/shopping", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });
        Assert.Empty(_list.GetAll());

        var week = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week?from={Iso(_today)}", UriKind.Relative)));
        Assert.Contains("Aus dem Tiefkühler: Nichts zu kochen oder einzukaufen.", week, StringComparison.Ordinal);

        _ = await PostAsync("/week", FreezerEndpoints.TakeOutPath, new() { ["id"] = meal.Id });
        _ = await PostAsync("/week", FreezerEndpoints.TakeOutPath, new() { ["id"] = meal.Id });

        // Without a choice the whole household eats (Luca and Robin): two portions out, once.
        Assert.Equal(1, Freezer.PortionsOf(_pantry.All(), "gratin"));
        Assert.True(Assert.Single(_plan.GetAll()).FreezerDone);
    }

    [Fact]
    public async Task Freezer_PlanWithoutPickedDay_OrEmptyFreezer_PlansNothing()
    {
        _ = _pantry.PutInFreezer("gratin", "Kartoffelgratin", 1, _today);

        _ = await PostAsync("/recipes", FreezerEndpoints.PlanPath, new() { ["recipeId"] = "gratin" });
        _ = await _client.GetAsync(new Uri($"/week/choose?day={Iso(_today)}&meal=Dinner", UriKind.Relative));
        _ = await PostAsync("/recipes", FreezerEndpoints.PlanPath, new() { ["recipeId"] = "curry" });

        Assert.Empty(_plan.GetAll());
    }
}
