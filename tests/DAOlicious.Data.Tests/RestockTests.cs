namespace DAOlicious.Data.Tests;

/// <summary>Restocking the basics (wish 47b): crossings, list lines and the staple list.</summary>
public sealed class RestockTests
{
    private static readonly DateOnly Day = new(2026, 12, 8);

    private static readonly Staple Cream = new("HAFERCREME", "Hafercreme", "dairy");

    private static readonly Staple Milk = new("LAKTOSEFREIE MILCH", "Laktosefreie Milch", "dairy", new PantryAmount(1, "l"));

    private static PantryItem Row(Staple staple, params PantryAmount[] amounts) => new(staple.Key, staple.Name, amounts, staple.Department, Day);

    [Fact]
    public void RemovedRow_IsDue()
    {
        Assert.Equal([Cream], Restock.Due([Cream], [Row(Cream)], []));
    }

    [Fact]
    public void AmountBelowTheThreshold_InTheSameUnit_IsDue_OtherUnitsAreIgnored()
    {
        Assert.Equal([Milk], Restock.Due([Milk], [Row(Milk, new PantryAmount(2, "l"))], [Row(Milk, new PantryAmount(0.5, "L"))]));
        Assert.Empty(Restock.Due([Milk], [Row(Milk, new PantryAmount(2, "l"))], [Row(Milk, new PantryAmount(500, "ml"))]));
        Assert.Empty(Restock.Due([Milk], [Row(Milk, new PantryAmount(2, "l"))], [Row(Milk, new PantryAmount(1, "l"))]));
    }

    [Fact]
    public void AlreadyLowBefore_IsNotDueAgain()
    {
        Assert.Empty(Restock.Due([Milk], [Row(Milk, new PantryAmount(0.5, "l"))], [Row(Milk, new PantryAmount(0.2, "l"))]));
        Assert.Empty(Restock.Due([Cream], [], []));
    }

    [Fact]
    public void WithoutThreshold_OnlyRemovalCounts_AndNoStapleNeverCounts()
    {
        Assert.Empty(Restock.Due([Cream], [Row(Cream, new PantryAmount(2, null))], [Row(Cream, new PantryAmount(1, null))]));
        Assert.Empty(Restock.Due([], [Row(Cream)], []));
    }

    [Fact]
    public void Lines_OnePerDueStaple_NotWhenAnOpenLineExists_TickedLinesDoNotCount()
    {
        var ids = 0;
        var openCream = new ShoppingEntry("x", "Hafercreme", null, null, null, [], false, null, null, false);
        var tickedMilk = new ShoppingEntry("y", "Laktosefreie Milch", null, null, null, [], false, null, null, true);

        var lines = Restock.Lines([Cream, Milk], [openCream, tickedMilk], () => $"r{++ids}");

        var line = Assert.Single(lines);
        Assert.Equal(("r1", "Laktosefreie Milch", Restock.Batch, "dairy"), (line.Id, line.Name, line.Batch, line.Department));
    }

    [Fact]
    public void Set_AddsReplacesAndRemoves_WithAnExplicitState()
    {
        IReadOnlyList<Staple> staples = Restock.Set([], Cream, on: true);
        Assert.Equal([Cream], staples);
        Assert.Same(staples, Restock.Set(staples, Milk, on: false));

        staples = Restock.Set(staples, Cream with { Below = new PantryAmount(2, "dl") }, on: true);
        Assert.Equal(new PantryAmount(2, "dl"), Assert.Single(staples).Below);
        Assert.Null(Assert.Single(Restock.Set(staples, Cream with { Below = new PantryAmount(0, "dl") }, on: true)).Below);

        Assert.Empty(Restock.Set(staples, Cream, on: false));
    }

    [Fact]
    public void Set_KeepsAtMostTheLimit()
    {
        IReadOnlyList<Staple> full = [.. Enumerable.Range(0, Restock.MaxStaples).Select(i => new Staple($"K{i}", $"Item {i}", "other"))];

        Assert.Same(full, Restock.Set(full, Cream, on: true));
        Assert.Equal("dairy", Restock.Set(full, full[0] with { Department = "dairy" }, on: true)[0].Department);
    }
    [Fact]
    public void Shelf_PutsAbsentStaplesAtTheEndOfTheirDepartment_AndAddsDepartmentsOnlyTheyHold()
    {
        var oil = new Staple("RAPSOEL", "Rapsöl", "pantry");
        var butter = new PantryItem("BUTTER", "Butter", [], "dairy", Day);

        var shelf = Restock.Shelf([butter, Row(Cream)], [Cream, Milk, oil]);

        var (_, dairyItems, dairyAbsent) = Assert.Single(shelf, g => g.Department == "dairy");
        Assert.Equal(["Butter", "Hafercreme"], dairyItems.Select(i => i.Name));
        Assert.Equal([Milk], dairyAbsent);
        var (_, pantryItems, pantryAbsent) = Assert.Single(shelf, g => g.Department == "pantry");
        Assert.Empty(pantryItems);
        Assert.Equal([oil], pantryAbsent);
        Assert.Empty(Restock.Shelf([], []));
    }
}
