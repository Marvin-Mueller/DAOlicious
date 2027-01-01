using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Shopping;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Web.Tests;

/// <summary>The finished week before the household's shopping day (docs/features/week-fill.md).</summary>
public sealed partial class MealPlanEndpointsTests
{
    [Fact]
    public async Task Proposal_BeforeTheShoppingDay_ShowsTheWeek_AndPlansItOnlyWhenTaken()
    {
        ShopsOn(_today.AddDays(1));
        ManyDinners();
        var week = ShoppingDay.WeekToPlan(_today.AddDays(1).DayOfWeek, _today)!.Value;
        var open = WeekFill.OpenEvenings([], week, _today).Count;

        var start = await StartPage();
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(MealPlanEndpoints.WeekUrl(week), UriKind.Relative)));

        Assert.Contains("data-testid=\"week-proposal\"", start, StringComparison.Ordinal);
        Assert.Equal(open, page.Split("class=\"week-proposal__dish\"").Length - 1);
        Assert.Empty(_plan.GetAll());
        Assert.Empty(_list.GetAll());

        _ = await PostAsync("/", "/week/fill", new() { [MealPlanEndpoints.WeekParam] = Iso(week) });

        Assert.Equal(open, _plan.GetAll().Count);
        Assert.All(_plan.GetAll(), m => Assert.Contains($"href=\"/recipe/{m.RecipeId}\" class=\"week-proposal__dish\"", page, StringComparison.Ordinal));
        Assert.Empty(_list.GetAll());
        Assert.DoesNotContain("data-testid=\"week-proposal\"", await StartPage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Proposal_OtherDays_IsNotThere()
    {
        ShopsOn(_today.AddDays(3));
        ManyDinners();

        Assert.DoesNotContain("data-testid=\"week-proposal\"", await StartPage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Proposal_UnreadableRecipes_WeekPageSaysSo_InsteadOfFailing()
    {
        ShopsOn(_today.AddDays(1));
        ManyDinners();
        var week = ShoppingDay.WeekToPlan(_today.AddDays(1).DayOfWeek, _today)!.Value;
        _query.Failure = new SqliteException("unable to open database file", 14);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(MealPlanEndpoints.WeekUrl(week), UriKind.Relative)));

        Assert.Contains("Rezepte gerade nicht erreichbar", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"week-proposal\"", page, StringComparison.Ordinal);
    }

    private void ManyDinners() => _query.Items.AddRange(Enumerable.Range(0, 10).Select(i =>
        new RecipeListItem($"r{i}", $"Rezept {i}", "manual", Verdict.Green, false, [], Tags: ["hauptgericht"])));

    /// <summary>Three big trips on the weekday of <paramref name="day"/>, one each week before it.</summary>
    private void ShopsOn(DateOnly day)
    {
        var walks = new MarketWalkOrderStore(Path.Combine(_dir, MarketWalkOrderStore.FileName));
        walks.Record(
            from weeks in Enumerable.Range(1, ShoppingDay.MinWeeks)
            from line in Enumerable.Range(0, ShoppingDay.MinLines)
            select new WalkTick("", $"item{line}", "other", new DateTimeOffset(day.AddDays(-7 * weeks), new TimeOnly(12, line), TimeSpan.Zero)));
    }
}
