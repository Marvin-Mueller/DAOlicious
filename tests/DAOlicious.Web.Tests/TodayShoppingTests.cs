using DAOlicious.Data;

namespace DAOlicious.Web.Tests;

/// <summary>The way to the shopping list on the start page, on the usual shopping day only.</summary>
public sealed partial class MealPlanEndpointsTests
{
    private const string ShoppingRow = "data-testid=\"today-shopping\"";

    [Fact]
    public async Task ShoppingDay_WithOpenLines_LeadsToTheList_AboveTodaysDish()
    {
        ShopsOn(_today);
        Assert.DoesNotContain(ShoppingRow, await StartPage(), StringComparison.Ordinal);
        _ = _list.AddOwn("Milch");
        _ = _list.AddOwn("Brot");

        var html = await StartPage();

        var row = html.IndexOf(ShoppingRow, StringComparison.Ordinal);
        Assert.InRange(row, 0, html.IndexOf("data-testid=\"today-card\"", StringComparison.Ordinal));
        Assert.Contains("2 offen", html[row..], StringComparison.Ordinal);

        _list.SetDone([.. _list.GetAll().Select(l => (ShoppingList.KeyOf(l.Name), true))]);
        Assert.DoesNotContain(ShoppingRow, await StartPage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShoppingRow_CountsLinesLikeTheList_NotEntries()
    {
        ShopsOn(_today);
        foreach (var recipe in new[] { "r1", "r2" })
        {
            _list.SetRecipe(recipe, [new ShoppingEntry($"e-{recipe}", "Kartoffeln", 400, "g", null, [], false, recipe, recipe, false)]);
        }

        _ = _list.AddOwn("Brot");

        var html = await StartPage();

        Assert.Contains("2 offen", html[html.IndexOf(ShoppingRow, StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShoppingRow_IsNotThere_OnOtherDays()
    {
        ShopsOn(_today.AddDays(1));
        _ = _list.AddOwn("Milch");

        Assert.DoesNotContain(ShoppingRow, await StartPage(), StringComparison.Ordinal);
    }
}
