using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Staples in the household folder and the restock line a pantry change brings (wish 47b).</summary>
public sealed class StapleStoreTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-staples-" + Guid.NewGuid().ToString("N"));
    private readonly HouseholdStores _stores;

    public StapleStoreTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _stores = new HouseholdStores("h1", new HouseholdFolder(_dir), TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Set_StoresInTheHouseholdFolder_AndIgnoresBadInput()
    {
        Assert.True(_stores.Staples.Set(" Hafercreme ", "dairy", on: true));
        Assert.False(_stores.Staples.Set("Hafercreme", "dairy", on: true));
        Assert.False(_stores.Staples.Set("", "dairy", on: true));
        Assert.False(_stores.Staples.Set("Milch", "dairy", on: true, below: -1));

        var staple = Assert.Single(new StapleStore(new HouseholdFolder(_dir)).All());
        Assert.Equal(("Hafercreme", "dairy", ShoppingList.KeyOf("Hafercreme")), (staple.Name, staple.Department, staple.Key));
        Assert.True(File.Exists(Path.Combine(_dir, StapleStore.FileName)));
        Assert.Contains(StapleStore.FileName, DAOlicious.Web.Operations.DataFiles.NextToProfiles);
    }

    [Fact]
    public void UsingUpAStaple_PutsOneLineOnTheList_OnlyAtTheCrossing()
    {
        _ = _stores.Staples.Set("Hafercreme", "dairy", on: true);
        _ = _stores.Pantry.Add("Hafercreme", "dairy", Today);
        _ = _stores.Pantry.Add("Reis", "pantry", Today);

        Assert.True(_stores.Pantry.UseUp(ShoppingList.KeyOf("Hafercreme")));
        Assert.True(_stores.Pantry.UseUp(ShoppingList.KeyOf("Reis")));

        var line = Assert.Single(_stores.ShoppingList.GetAll());
        Assert.Equal(("Hafercreme", Restock.Batch, "dairy"), (line.Name, line.Batch, line.Department));

        // Removed from the list: it stays removed until the next crossing.
        _stores.ShoppingList.Clear();
        _ = _stores.Pantry.Add("Linsen", "pantry", Today);
        Assert.Empty(_stores.ShoppingList.GetAll());
    }

    [Fact]
    public void FallingBelowTheThreshold_PutsItOnTheList_NotTwice()
    {
        _ = _stores.Staples.Set("Laktosefreie Milch", "dairy", on: true, below: 1, unit: "l");
        _ = _stores.Pantry.Add("Laktosefreie Milch", "dairy", Today);
        var key = ShoppingList.KeyOf("Laktosefreie Milch");
        _ = _stores.Pantry.Update(key, 2, "l", null);
        Assert.Empty(_stores.ShoppingList.GetAll());

        _ = _stores.Pantry.Update(key, 0.5, "l", null);
        _ = _stores.Pantry.UseUp(key);

        _ = Assert.Single(_stores.ShoppingList.GetAll(), e => e.Batch == Restock.Batch);
    }
}
