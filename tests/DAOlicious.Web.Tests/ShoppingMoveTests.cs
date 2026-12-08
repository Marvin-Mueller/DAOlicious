using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Moving a shopping list line to another department (aisle).</summary>
public sealed class ShoppingMoveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-shop-move-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingListStore _store;

    public ShoppingMoveTests()
    {
        _store = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static ShoppingEntry Entry(string id, string name, string recipe, string? department) =>
        new(id, name, 1, "Stück", null, [], false, recipe, recipe, false, Department: department);

    [Fact]
    public void Move_SetsTheDepartmentOfEveryEntryOfTheLine()
    {
        _store.SetRecipe("a", [Entry("1", "Rahm", "a", "dairy"), Entry("2", "Apfel", "a", "produce")]);
        _store.SetRecipe("b", [Entry("3", "rahm", "b", null)]);

        Assert.True(_store.Move(ShoppingList.KeyOf("Rahm"), "chilled"));

        var entries = new ShoppingListStore(_store.FilePath).GetAll();
        Assert.Equal(["chilled", "produce", "chilled"], entries.Select(e => e.Department));
        var line = Assert.Single(ShoppingList.Merge(entries), l => l.Name == "Rahm");
        Assert.Equal("chilled", line.Department);
    }

    [Fact]
    public void Move_ToOther_StoresNoDepartment_LikeAnOwnEntry()
    {
        _store.SetRecipe("a", [Entry("1", "Rahm", "a", "dairy")]);

        Assert.True(_store.Move(ShoppingList.KeyOf("Rahm"), ShoppingDepartments.Other));

        Assert.Null(Assert.Single(_store.GetAll()).Department);
        Assert.Equal(ShoppingDepartments.Other, Assert.Single(ShoppingList.Merge(_store.GetAll())).Department);
    }

    [Theory]
    [InlineData("rahm", "garden")]
    [InlineData("rahm", "")]
    [InlineData("rahm", null)]
    [InlineData("", "chilled")]
    [InlineData(null, "chilled")]
    [InlineData("brot", "chilled")]
    public void Move_UnknownDepartmentOrLine_ChangesNothing(string? key, string? department)
    {
        _store.SetRecipe("a", [Entry("1", "Rahm", "a", "dairy")]);
        var version = _store.Version;

        Assert.False(_store.Move(key, department));

        Assert.Equal("dairy", Assert.Single(_store.GetAll()).Department);
        Assert.Equal(version, _store.Version);
    }

    [Fact]
    public void Move_ToTheSameDepartment_DoesNotWrite()
    {
        _store.SetRecipe("a", [Entry("1", "Rahm", "a", "dairy")]);
        var version = _store.Version;

        Assert.True(_store.Move(ShoppingList.KeyOf("Rahm"), "dairy"));

        Assert.Equal(version, _store.Version);
    }
}
