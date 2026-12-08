using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Shopping;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"Fill the week" within the weekly budget, end to end (docs/features/budget.md point 8).</summary>
public sealed partial class MealPlanEndpointsTests
{
    /// <summary>A main dish with one bought ingredient, so its cost is that ingredient's price.</summary>
    private void SeedPricedDish(string id, string ingredient)
    {
        _query.Items.Add(new RecipeListItem(id, id, "manual", Verdict.Green, false, [], Tags: ["hauptgericht"]));
        _query.Setup(id, new RecipeDetail(id, id, "manual", Verdict.Green, false,
            [new($"500 g {ingredient}", ingredient, 500, "g", "Defining")], [], []));
    }

    [Fact]
    public async Task Fill_WithBudget_TakesTheCheaperDishes_AndStopsAtTheBudget()
    {
        SeedPricedDish("dear", "Rindsfilet");
        SeedPricedDish("cheap", "Linsen");
        SeedPricedDish("middle", "Poulet");
        using (var scope = _factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<PlanSettingsStore>().SetBudget(13);
            _ = scope.ServiceProvider.GetRequiredService<ShoppingPriceStore>().Note(
                [("Rindsfilet", "30"), ("Linsen", "3"), ("Poulet", "9")], null, DateTimeOffset.UtcNow);
        }

        _ = await _client.GetAsync(new Uri($"/profil/waehlen?id={_robin.Id}", UriKind.Relative));
        var week = MealPlanEndpoints.WeekUrl(_today);
        var weekStart = MealPlan.WeekStart(_today);
        var open = MealPlan.Days(weekStart).Count(d => d >= _today);

        var resp = await PostAsync(week, "/woche/fuellen", new() { [MealPlanEndpoints.WeekParam] = Iso(weekStart) });

        // 3 + 9 fit into 13, the fillet (30) would not; with one open evening only the cheapest.
        var expected = open >= 2 ? new[] { "cheap", "middle" } : ["cheap"];
        Assert.Equal(expected, _plan.GetAll().OrderBy(m => m.Day).Select(m => m.RecipeId));
        var stopped = open > expected.Length;
        Assert.Equal(
            $"{week}&gefuellt={expected.Length}{(stopped ? "&budgetvoll=1" : "")}",
            resp.Headers.Location?.OriginalString);
        if (stopped)
        {
            var page = WebUtility.HtmlDecode(await _client.GetStringAsync(resp.Headers.Location));
            Assert.Contains("Mehr hätte das Budget überschritten", page, StringComparison.Ordinal);
        }
    }
}
