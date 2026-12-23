using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Left-out foods in the store: beside the list until their recipe goes, bought anyway on a tap.</summary>
public sealed class ShoppingLeftOutStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-left-out-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingListStore _store;

    public ShoppingLeftOutStoreTests()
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

    private static ShoppingEntry[] Pasta() =>
    [
        new("1", "Knoblauch", 1, "Zehe", null, ["Alex"], true, "pasta", "Pasta", false, LeftOut: true),
        new("2", "Nudeln", 200, "g", null, [], false, "pasta", "Pasta", false),
        new("3", "Butter", 20, "g", null, [], false, "pasta", "Pasta", false),
    ];

    private IEnumerable<string> Bought() => _store.GetAll().Select(e => e.Name);

    [Fact]
    public void LeftOutFood_IsBesideTheList_AndSurvivesOtherChangesAndReload()
    {
        _store.SetRecipe("pasta", Pasta());
        _ = _store.AddOwn("Brot");
        _store.Toggle("NUDELN");
        _store.RemoveDone();

        Assert.Equal(["Butter", "Brot"], Bought());
        Assert.Equal("Knoblauch", Assert.Single(new ShoppingListStore(_store.FilePath).LeftOut()).Name);
    }

    [Fact]
    public void LeftOutFood_GoesWithItsRecipe()
    {
        _store.SetRecipe("pasta", Pasta());
        _ = _store.AddOwn("Brot");
        _store.RemoveRecipe("pasta");

        Assert.Empty(_store.LeftOut());
        Assert.Equal(["Brot"], Bought());
    }

    [Fact]
    public void LeftOutFood_GoesWhenTheLastLineOfItsRecipeIsPutAway()
    {
        _store.SetRecipe("pasta", Pasta());
        _store.SetDone([("NUDELN", true), ("BUTTER", true)]);
        _ = _store.TakeDone();

        Assert.Empty(_store.LeftOut());
    }

    [Fact]
    public void OwnLineOfTheSameName_IsTickedOnItsOwn()
    {
        _store.SetRecipe("pasta", Pasta());
        _ = _store.AddOwn("Knoblauch");
        _store.Toggle("KNOBLAUCH");

        Assert.True(Assert.Single(_store.GetAll(), e => e.Name == "Knoblauch").Done);
        Assert.Empty(_store.LeftOut());
        _store.RemoveDone();
        _ = Assert.Single(_store.LeftOut());
    }

    [Fact]
    public void BoughtAnyway_StaysWhenTheRecipeIsAddedAgain()
    {
        _store.SetRecipe("pasta", Pasta());
        _store.BuyLeftOut("KNOBLAUCH");

        Assert.Empty(_store.LeftOut());
        Assert.True(Assert.Single(_store.GetAll(), e => e.Name == "Knoblauch").NoSubstituteKnown);

        _store.SetRecipe("pasta", Pasta());
        Assert.Contains("Knoblauch", Bought());
    }

    [Fact]
    public void TickedBeforeItWasLeftOut_IsAnOpenLineWhenBoughtAnyway()
    {
        _store.SetRecipe("pasta", [.. Pasta().Select(e => e with { LeftOut = null })]);
        _store.Toggle("KNOBLAUCH");
        _store.SetRecipe("pasta", Pasta());
        _store.BuyLeftOut("KNOBLAUCH");

        Assert.False(Assert.Single(_store.GetAll(), e => e.Name == "Knoblauch").Done);
    }

    [Theory]
    [InlineData("week:2026-12-28")]
    [InlineData(null)]
    public void BoughtAnyway_CountsForTheSameDishFromElsewhere(string? batch)
    {
        _store.SetRecipe("pasta", Pasta(), "week:2026-12-21");
        _store.BuyLeftOut("KNOBLAUCH");
        _store.SetRecipe("pasta", Pasta(), batch);

        Assert.Equal(2, _store.GetAll().Count(e => e.Name == "Knoblauch"));
    }

    [Fact]
    public void SubstituteBoughtAnyway_StaysWhenTheRecipeIsAddedAgain()
    {
        ShoppingEntry[] swapped = [new("1", "Hafersahne", 100, "ml", "Sahne", ["Alex"], false, "pasta", "Pasta", false, LeftOut: true)];
        _store.SetRecipe("pasta", swapped);
        _store.BuyLeftOut("SAHNE");
        _store.SetRecipe("pasta", swapped);

        Assert.Equal(["Hafersahne"], Bought());
    }

    [Fact]
    public void LineFromBeforeTheChange_IsLeftOutWhenTheRecipeIsAddedAgain()
    {
        _store.SetRecipe("pasta", [.. Pasta().Select(e => e with { LeftOut = null })]);
        _store.SetRecipe("pasta", Pasta());

        Assert.DoesNotContain("Knoblauch", Bought());
    }

    [Fact]
    public void UnknownKey_ChangesNothing()
    {
        _store.SetRecipe("pasta", Pasta());
        var version = _store.Version;

        _store.BuyLeftOut("NUDELN");
        _store.BuyLeftOut(null);
        _store.SetDone([("GIBT ES NICHT", true)]);

        Assert.Equal(version, _store.Version);
    }
}
