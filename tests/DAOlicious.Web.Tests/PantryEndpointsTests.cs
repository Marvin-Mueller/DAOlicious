using System.Net;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Zu Hause" (wish 20b): put away from the list, add by hand, item sheet, page.</summary>
public sealed partial class ShoppingEndpointsTests
{
    private PantryStore Pantry => new(new HouseholdFolder(_dir));

    [Fact]
    public async Task PutAway_MovesTickedLinesHome_AndKeepsOpenOnes()
    {
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });
        var potatoes = _list.GetAll().Single(e => e.Name == "Kartoffeln");
        _list.Toggle(DAOlicious.Data.ShoppingList.KeyOf(potatoes.Name));

        var resp = await PostAsync(ShoppingEndpoints.PagePath, PantryEndpoints.PutAwayPath, []);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(PantryEndpoints.PagePath, resp.Headers.Location?.OriginalString);
        var item = Assert.Single(Pantry.All());
        Assert.Equal("Kartoffeln", item.Name);
        Assert.Equal([new DAOlicious.Data.PantryAmount(800, "g")], item.Amounts);
        Assert.DoesNotContain(_list.GetAll(), e => e.Name == "Kartoffeln");
        Assert.Contains(_list.GetAll(), e => e.Name == "Laktosefreie Sahne");
    }

    [Fact]
    public async Task AddAndEdit_ShowOnThePage_UsedUpRemoves()
    {
        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.AddPath, new() { ["name"] = "Basmatireis", ["department"] = "pantry" });
        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.UpdatePath,
            new() { ["key"] = "BASMATIREIS", ["amount"] = "0,5", ["unit"] = "kg", ["opened"] = "2026-12-01" });

        var item = Assert.Single(Pantry.All());
        Assert.Equal([new DAOlicious.Data.PantryAmount(0.5, "kg")], item.Amounts);
        Assert.Equal(new DateOnly(2026, 12, 1), item.Opened);
        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(PantryEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("Basmatireis", html, StringComparison.Ordinal);
        Assert.Contains("offen seit", html, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"page\"", html, StringComparison.Ordinal);

        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.UseUpPath, new() { ["key"] = "BASMATIREIS" });
        Assert.Empty(Pantry.All());
    }

    [Fact]
    public async Task Update_WithAnUnreadableAmount_ChangesNothing()
    {
        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.AddPath, new() { ["name"] = "Tee", ["department"] = "" });

        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.UpdatePath,
            new() { ["key"] = "TEE", ["amount"] = "viel", ["unit"] = "", ["opened"] = "2026-12-01" });

        Assert.Null(Assert.Single(Pantry.All()).Opened);
    }

    [Fact]
    public async Task EmptyPantry_ShowsTheWayBackToTheList_AndTheListLinksHome()
    {
        var home = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(PantryEndpoints.PagePath, UriKind.Relative)));
        var list = await _client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative));

        Assert.Contains("Noch nichts zu Hause", home, StringComparison.Ordinal);
        Assert.Contains($"href=\"{PantryEndpoints.PagePath}\"", list, StringComparison.Ordinal);
    }
}
