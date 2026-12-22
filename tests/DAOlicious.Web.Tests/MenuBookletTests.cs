using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Tests;

/// <summary>Which days a printed menu covers (docs/features/menu-booklet.md).</summary>
public sealed class MenuRangeTests
{
    private static readonly DateOnly Tuesday = new(2026, 12, 22);

    private static PlannedMeal On(int day) => new($"m{day}", new DateOnly(2026, 12, day), MealSlot.Dinner, "r", "R", "alle");

    [Fact]
    public void AWeek_IsCutToItsDaysWithDishes_FromToday()
    {
        var range = MenuRange.For(new DateOnly(2026, 12, 21), null, [On(21), On(24), On(26), On(29)], Tuesday);

        Assert.Equal((new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26)), (range.From, range.To));
    }

    [Fact]
    public void AWeekWithOnlyPastDishes_ShowsThem_AndAnEmptyOneIsWhole()
    {
        var past = MenuRange.For(null, null, [On(21)], Tuesday);
        var empty = MenuRange.For(null, null, [], Tuesday);

        Assert.Equal((new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 21)), (past.From, past.To));
        Assert.Equal((new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27)), (empty.From, empty.To));
    }

    [Fact]
    public void GivenDays_Count_SwappedOrTooLongIsCorrected()
    {
        var swapped = MenuRange.For(new DateOnly(2026, 12, 26), new DateOnly(2026, 12, 24), [], Tuesday);
        var year = MenuRange.For(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), [], Tuesday);
        var last = MenuRange.For(DateOnly.MaxValue, DateOnly.MaxValue, [], Tuesday);

        Assert.Equal((new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26)), (swapped.From, swapped.To));
        Assert.Equal(new DateOnly(2026, 1, MenuRange.MaxDays), year.To);
        Assert.Equal(DateOnly.MaxValue, last.To);
    }
}

/// <summary>The menu page over the week plan.</summary>
public sealed partial class MealPlanEndpointsTests
{
    private async Task<string> MenuPage(string query) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week/menu{query}", UriKind.Relative)));

    private static int Count(string page, string part) => page.Split(part).Length - 1;

    private string Days(int from, int to) => $"?from={MealPlanEndpoints.Iso(_today.AddDays(from))}&to={MealPlanEndpoints.Iso(_today.AddDays(to))}";

    [Fact]
    public async Task Menu_PrintsOverviewRecipesAndList_WithTheSubstituteInPlace()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        var page = await MenuPage(Days(0, 0) + "&title=Festessen");

        Assert.Contains("Festessen", page, StringComparison.Ordinal);
        Assert.Equal(1, Count(page, "data-testid=\"menu-cover\""));
        Assert.Equal(1, Count(page, "data-testid=\"menu-recipe\""));
        Assert.Contains("Laktosefreie Sahne", page, StringComparison.Ordinal);
        Assert.Contains("statt Sahne", page, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"menu-shopping\"", page, StringComparison.Ordinal);
        Assert.Contains("Kein medizinisches Versprechen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_TheSameDishForTheSamePeople_HasOneRecipe_AnotherPartyItsOwn()
    {
        _ = _plan.Add(_today, MealSlot.Lunch, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        Assert.Equal(1, Count(await MenuPage(Days(0, 0)), "data-testid=\"menu-recipe\""));

        _ = _plan.Add(_today.AddDays(1), MealSlot.Dinner, "gratin", "Kartoffelgratin", DAOlicious.Web.Profiles.ProfileStore.DefaultId, _today);
        Assert.Equal(2, Count(await MenuPage(Days(0, 1)), "data-testid=\"menu-recipe\""));
    }

    [Fact]
    public async Task Menu_PartsSwitchedOff_LeaveOnlyTheOverview()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        var page = await MenuPage(Days(0, 0) + "&show=menu");

        Assert.Contains("data-testid=\"menu-cover\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"menu-recipe\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"menu-shopping\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_OfAnOccasion_IsACard_WithOnlyThatMeal()
    {
        _ = _plan.Add(_today, MealSlot.Lunch, "other", "Mittagssuppe", _robin.Id, _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var occasion = new OccasionStore(new HouseholdFolder(_dir)).Set(_today, MealSlot.Dinner, "Geburtstag", new TimeOnly(18, 30), _today)!;

        var page = await MenuPage($"?occasion={occasion.Id}");

        Assert.Contains("menu-cover--card", page, StringComparison.Ordinal);
        Assert.Contains("Geburtstag", page, StringComparison.Ordinal);
        Assert.Contains("Hauptgang", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Mittagssuppe", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"menu-recipe\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?from=x&to=y&occasion=nope")]
    public async Task Menu_WithoutDishes_SaysSo(string query) =>
        Assert.Contains("Noch keine Gerichte", await MenuPage(query), StringComparison.Ordinal);
}
