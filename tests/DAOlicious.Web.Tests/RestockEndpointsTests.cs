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
}
