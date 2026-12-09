using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Immer im Haus" in the pantry item sheet and the restock line on the list (wish 47b).</summary>
public sealed partial class ShoppingEndpointsTests
{
    private StapleStore Staples => new(new HouseholdFolder(_dir));

    [Fact]
    public async Task Staple_FromTheItemSheet_ComesBackOnTheListWhenUsedUp()
    {
        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.AddPath, new() { ["name"] = "Hafercreme", ["department"] = "dairy" });
        var key = ShoppingList.KeyOf("Hafercreme");
        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(PantryEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("Immer im Haus", html, StringComparison.Ordinal);

        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.UpdatePath,
            new() { ["key"] = key, ["amount"] = "", ["unit"] = "", ["opened"] = "", ["staple-shown"] = "1", ["staple"] = "1" });
        Assert.Equal("Hafercreme", Assert.Single(Staples.All()).Name);

        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.UseUpPath, new() { ["key"] = key });

        var line = Assert.Single(_list.GetAll(), e => e.Name == "Hafercreme");
        Assert.Equal(Restock.Batch, line.Batch);
        var list = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("data-restock-note", list, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Staple_SwitchedOffInTheSheet_IsRemoved_AndThresholdIsKept()
    {
        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.AddPath, new() { ["name"] = "Milch", ["department"] = "dairy" });
        var key = ShoppingList.KeyOf("Milch");
        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.UpdatePath,
            new() { ["key"] = key, ["amount"] = "2", ["unit"] = "l", ["opened"] = "", ["staple-shown"] = "1", ["staple"] = "1", ["below"] = "1" });
        Assert.Equal(new PantryAmount(1, "l"), Assert.Single(Staples.All()).Below);

        _ = await PostAsync(PantryEndpoints.PagePath, PantryEndpoints.UpdatePath,
            new() { ["key"] = key, ["amount"] = "2", ["unit"] = "l", ["opened"] = "", ["staple-shown"] = "1" });

        Assert.Empty(Staples.All());
    }
    [Fact]
    public async Task Staple_FromTheListSheet_IsSetByName_AndOnKeepsAThresholdSetEarlier()
    {
        var resp = await PostAsync(ShoppingEndpoints.PagePath, StapleEndpoints.StaplePath,
            new() { ["name"] = "Reisnudeln", ["department"] = "pantry", ["staple"] = "1" });
        Assert.Equal(ShoppingEndpoints.PagePath, resp.Headers.Location?.OriginalString);
        Assert.Equal(new Staple("REISNUDELN", "Reisnudeln", "pantry"), Assert.Single(Staples.All()));

        _ = Staples.Set("Milch", "dairy", on: true, below: 1, unit: "l");
        _ = await PostAsync(ShoppingEndpoints.PagePath, StapleEndpoints.StaplePath, new() { ["name"] = "Milch", ["department"] = "dairy", ["staple"] = "1" });
        Assert.Equal(new PantryAmount(1, "l"), Assert.Single(Staples.All(), s => s.Name == "Milch").Below);

        _ = _list.AddOwn("Reisnudeln");
        var list = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("data-staple-keys=\"REISNUDELN|MILCH\"", list, StringComparison.Ordinal);

        _ = await PostAsync(ShoppingEndpoints.PagePath, StapleEndpoints.StaplePath, new() { ["name"] = "Reisnudeln", ["department"] = "pantry" });
        Assert.Equal("Milch", Assert.Single(Staples.All()).Name);
    }

    [Fact]
    public async Task AbsentStaple_ShowsMutedOnZuHause_AndGoesOnTheListOnce()
    {
        _ = Staples.Set("Hafercreme", "dairy", on: true);
        var home = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(PantryEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("data-absent-staple", home, StringComparison.Ordinal);
        Assert.Contains("Nicht da", home, StringComparison.Ordinal);
        Assert.Contains("Auf die Liste", home, StringComparison.Ordinal);

        var key = ShoppingList.KeyOf("Hafercreme");
        var resp = await PostAsync(PantryEndpoints.PagePath, StapleEndpoints.ToListPath, new() { ["key"] = key });
        _ = await PostAsync(PantryEndpoints.PagePath, StapleEndpoints.ToListPath, new() { ["key"] = key });
        Assert.Equal(PantryEndpoints.PagePath, resp.Headers.Location?.OriginalString);
        Assert.Equal(Restock.Batch, Assert.Single(_list.GetAll()).Batch);

        home = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(PantryEndpoints.PagePath, UriKind.Relative)));
        Assert.Contains("Nicht da · steht auf der Liste", home, StringComparison.Ordinal);
        Assert.DoesNotContain(">Auf die Liste", home, StringComparison.Ordinal);

        _ = await PostAsync(PantryEndpoints.PagePath, StapleEndpoints.StaplePath,
            new() { ["name"] = "Hafercreme", ["department"] = "dairy", ["back"] = StapleEndpoints.BackHome });
        Assert.Empty(Staples.All());
    }

    [Fact]
    public async Task Cooked_AStapleRunsOut_TheNoticeSaysItIsOnTheListAgain()
    {
        _ = Pantry.Add("Laktosefreie Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = Staples.Set("Laktosefreie Sahne", "dairy", on: true);

        _ = await PostAsync(CookPath, PantryCookedEndpoints.CookedPath,
            new() { ["recipeId"] = "gratin", ["schritt"] = "3", ["leer"] = "LAKTOSEFREIE SAHNE" });

        Assert.Equal(Restock.Batch, Assert.Single(_list.GetAll(), e => e.Name == "Laktosefreie Sahne").Batch);
        var done = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"{CookPath}?{PantryCookedEndpoints.DoneParam}=1", UriKind.Relative)));
        Assert.Contains("Laktosefreie Sahne steht wieder auf der Liste.", done, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Staple_SwitchedOffline_ComesWithTheSync_AndAReplayChangesNothing()
    {
        _ = Staples.Set("Milch", "dairy", on: true, below: 1, unit: "l");
        Dictionary<string, string> on = new() { ["stapleName"] = "Hafercreme", ["stapleDepartment"] = "dairy", ["stapleOn"] = "true" };

        var resp = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.SyncPath, on);
        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.SyncPath, on);
        // A replayed "on" keeps the threshold set at home.
        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.SyncPath,
            new() { ["stapleName"] = "Milch", ["stapleDepartment"] = "", ["stapleOn"] = "true" });

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.Equal(["Milch", "Hafercreme"], Staples.All().Select(s => s.Name));
        Assert.Equal(new PantryAmount(1, "l"), Staples.All()[0].Below);
        Assert.Equal("dairy", Staples.All()[1].Department);

        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.SyncPath,
            new() { ["stapleName"] = "Milch", ["stapleDepartment"] = "dairy", ["stapleOn"] = "false" });
        Assert.Equal("Hafercreme", Assert.Single(Staples.All()).Name);
    }

    [Fact]
    public async Task Staple_SyncWithMismatchedFields_IsRejected()
    {
        var resp = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.SyncPath,
            new() { ["stapleName"] = "Hafercreme", ["stapleOn"] = "true" });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(Staples.All());
    }

    [Fact]
    public async Task ListSheet_CarriesTheLineKey_ForTheOfflineSwitch()
    {
        _ = _list.AddOwn("Reisnudeln");

        var list = await _client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative));

        Assert.Matches("action=\"/einkauf/immer-im-haus\"[^>]*>[\\s\\S]*?name=\"key\"[^>]*data-move-key", list);
    }
}
