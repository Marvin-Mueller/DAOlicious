using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The aisle memory through the endpoints: learnt by moving a line, used on "automatic".</summary>
public sealed partial class ShoppingEndpointsTests
{
    private ShoppingAisleMemory Memory => new(new HouseholdFolder(_dir));

    [Fact]
    public async Task MovedOwnItem_AddedAgainOnAutomatic_LandsInTheSameDepartment()
    {
        _ = await PostAsync(ShoppingEndpoints.PagePath, "/einkauf/eigener", new() { ["name"] = "Lampions", ["department"] = "other" });
        _ = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.MovePath,
            new() { ["key"] = ShoppingList.KeyOf("Lampions"), ["department"] = "frozen" });
        _list.Clear();

        var resp = await PostAsync(ShoppingEndpoints.PagePath, "/einkauf/eigener", new() { ["name"] = "lampions", ["department"] = "" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("frozen", Assert.Single(_list.GetAll()).Department);
    }

    [Fact]
    public async Task Move_OfALineThatIsGone_TeachesNothing()
    {
        var resp = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.MovePath,
            new() { ["key"] = ShoppingList.KeyOf("Kerzen"), ["department"] = "frozen" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Null(Memory.For("Kerzen"));
        Assert.False(File.Exists(Path.Combine(_dir, ShoppingAisleMemory.FileName)));
    }

    [Fact]
    public async Task ForgottenAisle_NextAutomaticAdd_GuessesAgain()
    {
        _ = await PostAsync(ShoppingEndpoints.PagePath, "/einkauf/eigener", new() { ["name"] = "Lampions", ["department"] = "frozen" });
        _list.Clear();

        var resp = await PostAsync(ShoppingEndpoints.PagePath, ShoppingEndpoints.ForgetAislePath,
            new() { ["key"] = ShoppingList.KeyOf("Lampions") });
        _ = await PostAsync(ShoppingEndpoints.PagePath, "/einkauf/eigener", new() { ["name"] = "Lampions", ["department"] = "" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Null(Memory.For("Lampions"));
        Assert.NotEqual("frozen", Assert.Single(_list.GetAll()).Department);
    }
}
