using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Meal prep in the week plan (docs/features/meal-prep.md): the "Vorkochen" sheet and shopping once.</summary>
public sealed partial class MealPlanEndpointsTests
{
    /// <summary>Saves the sheet; several values under one name ("tag") need a list of pairs, not a dictionary.</summary>
    private async Task<HttpResponseMessage> SaveBatchAsync(string id, DateOnly week, int freezer, params DateOnly[] days)
    {
        var page = await _client.GetStringAsync(new Uri($"/woche?ab={Iso(week)}", UriKind.Relative));
        List<KeyValuePair<string, string>> pairs =
        [
            new("id", id),
            new("einfrieren", freezer.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(MealPlanEndpoints.WeekParam, Iso(week)),
            new("__RequestVerificationToken", TokenPattern().Match(page).Groups[1].Value),
            .. days.Select(d => new KeyValuePair<string, string>("tag", Iso(d))),
        ];
        using var content = new FormUrlEncodedContent(pairs);
        return await _client.PostAsync(new Uri("/woche/vorkochen", UriKind.Relative), content);
    }

    [Fact]
    public async Task MealPrep_SheetPlansLaterDays_AndShowsTheBatch()
    {
        var later = _today.AddDays(3);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var batch = Assert.Single(_plan.GetAll());

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(_today)}", UriKind.Relative)));
        Assert.Contains("Vorkochen: Kartoffelgratin", page, StringComparison.Ordinal);

        var resp = await SaveBatchAsync(batch.Id, _today, 2, later);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var all = _plan.GetAll();
        Assert.Equal(2, Assert.Single(all, m => m.Id == batch.Id).FreezerPortions);
        Assert.Equal(batch.Id, Assert.Single(all, m => m.Day == later).CookedIn);

        var cooking = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(_today)}", UriKind.Relative)));
        Assert.Contains("Koch 4 Portionen auf einmal, der Rest ist für später. 2 Portionen davon kommen in den Tiefkühler.", cooking, StringComparison.Ordinal);
        var eating = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/woche?ab={Iso(later)}", UriKind.Relative)));
        Assert.Contains("Vorgekocht am", eating, StringComparison.Ordinal);
        Assert.Contains("Doch frisch kochen", eating, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MealPrep_WeekToShopping_BuysTheBatchOnce()
    {
        var later = _today.AddDays(2);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var batch = Assert.Single(_plan.GetAll());
        _ = await SaveBatchAsync(batch.Id, _today, 2, later);

        _ = await PostAsync("/woche", "/woche/einkauf", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });

        // The test recipe has no known servings: one whole recipe per meal it feeds (today, later)
        // and one for the freezer portions, all on one list entry of the cooking day.
        var lines = ShoppingList.Merge(_list.GetAll());
        Assert.Contains(lines, l => l.Name == "Kartoffeln" && l.Quantity == "2400 g");
    }

    [Fact]
    public async Task MealPrep_CookFresh_EndsTheLink()
    {
        var later = _today.AddDays(4);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        var batch = Assert.Single(_plan.GetAll());
        _ = await SaveBatchAsync(batch.Id, _today, 0, later);
        var eaten = Assert.Single(_plan.GetAll(), m => m.Day == later);

        _ = await MarkLeftoversAsync(eaten.Id, later, on: false);

        Assert.Null(Assert.Single(_plan.GetAll(), m => m.Day == later).CookedIn);
    }

    [Fact]
    public async Task MealPrep_UnknownOrPastBatch_KeepsThePlan()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        _ = _plan.Add(_today.AddDays(1), MealSlot.Lunch, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);

        var resp = await SaveBatchAsync("unknown", _today, 2, _today.AddDays(2));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(2, _plan.GetAll().Count);
    }
}
