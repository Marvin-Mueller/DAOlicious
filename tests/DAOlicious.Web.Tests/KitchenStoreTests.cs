using DAOlicious.Web.Household;
using DAOlicious.Web.Kitchens;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>What the household has said about its kitchen (docs/plans/kitchen-fit.md).</summary>
public sealed class KitchenStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-kitchen-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void WithoutAFile_NothingIsKnown_AndNothingIsWritten()
    {
        var store = new KitchenStore(new HouseholdFolder(_dir));

        store.SetOven(null);

        Assert.Equal(Kitchen.Unknown, store.Get());
        Assert.False(File.Exists(Path.Combine(_dir, KitchenStore.FileName)));
    }

    [Fact]
    public void TheOvenIsKept_AndCanBeForgotten()
    {
        new KitchenStore(new HouseholdFolder(_dir)).SetOven(OvenMode.Fan);

        var store = new KitchenStore(new HouseholdFolder(_dir));
        Assert.Equal(OvenMode.Fan, store.Get().Oven);
        Assert.Contains("\"Fan\"", File.ReadAllText(Path.Combine(_dir, KitchenStore.FileName)), StringComparison.Ordinal);

        store.SetOven(null);

        Assert.Null(new KitchenStore(new HouseholdFolder(_dir)).Get().Oven);
    }

    [Fact]
    public void TheBackupCarriesTheFile() => Assert.Contains(KitchenStore.FileName, DataFiles.NextToProfiles);
}
