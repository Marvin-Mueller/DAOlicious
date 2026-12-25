using System.Globalization;

namespace DAOlicious.Data.Tests;

/// <summary>Pure pantry rules (docs/features/pantry.md): put away, add, update, use up, group.</summary>
public sealed class PantryTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    private static ShoppingEntry Entry(string name, double? amount, string? unit, string? department = "dairy") =>
        new(Guid.NewGuid().ToString("N"), name, amount, unit, null, [], false, "r1", "Gratin", true, Department: department);

    [Fact]
    public void PutAway_MergesTheSameItem_AndSumsPerUnit()
    {
        var pantry = Pantry.PutAway([], [Entry("Hafermilch", 200, "ml"), Entry("hafermilch ", 300, "ML"), Entry("Hafermilch", 1, null)], Monday);

        var item = Assert.Single(pantry);
        Assert.Equal("HAFERMILCH", item.Key);
        Assert.Equal("Hafermilch", item.Name);
        Assert.Equal([new PantryAmount(500, "ml"), new PantryAmount(1, null)], item.Amounts);
        Assert.Equal("dairy", item.Department);
        Assert.Equal(Monday, item.Added);
        Assert.Equal(Pantry.FromTrip, item.Source);
    }

    [Fact]
    public void PutAway_AnItemAlreadyAtHome_AddsAmounts_KeepsTheOpenedDate()
    {
        var home = Pantry.Update(Pantry.PutAway([], [Entry("Gouda", 100, "g")], Monday), "GOUDA", new PantryAmount(40, "g"), Monday);

        var item = Assert.Single(Pantry.PutAway(home, [Entry("Gouda", 200, "g")], Thursday));

        Assert.Equal([new PantryAmount(240, "g")], item.Amounts);
        Assert.Equal(Thursday, item.Added);
        Assert.Equal(Monday, item.Opened);
    }

    [Fact]
    public void PutAway_WithoutAmountOrDepartment_KeepsTheItem_UnderOther()
    {
        var item = Assert.Single(Pantry.PutAway([], [Entry("Salz", null, null, department: null)], Monday));

        Assert.Empty(item.Amounts);
        Assert.Equal(ShoppingDepartments.Other, item.Department);
    }

    [Fact]
    public void Add_ByHand_IgnoresDoublesAndEmptyNames()
    {
        var pantry = Pantry.Add([], "  Reis   basmati ", "pantry", Monday);

        Assert.Same(pantry, Pantry.Add(pantry, "reis basmati", "produce", Thursday));
        Assert.Same(pantry, Pantry.Add(pantry, "   ", "produce", Thursday));
        var item = Assert.Single(pantry);
        Assert.Equal("Reis basmati", item.Name);
        Assert.Equal(Pantry.ByHand, item.Source);
        Assert.Equal("other", Pantry.Add([], "Tee", "nonsense", Monday)[0].Department);
    }

    [Fact]
    public void Update_SetsOneAmount_OrUnknown_AndTheOpenedDate()
    {
        var pantry = Pantry.PutAway([], [Entry("Rahm", 2, "dl"), Entry("Rahm", 1, "Becher")], Monday);

        var item = Assert.Single(Pantry.Update(pantry, "RAHM", new PantryAmount(1.5, " dl "), Thursday));
        Assert.Equal([new PantryAmount(1.5, "dl")], item.Amounts);
        Assert.Equal(Thursday, item.Opened);

        var cleared = Assert.Single(Pantry.Update(pantry, "RAHM", null, null));
        Assert.Empty(cleared.Amounts);
        Assert.Null(cleared.Opened);
    }

    [Fact]
    public void UseUp_RemovesOnlyThatItem()
    {
        var pantry = Pantry.Add(Pantry.Add([], "Reis", "pantry", Monday), "Tee", "drinks", Monday);

        Assert.Equal(["Tee"], Pantry.UseUp(pantry, "REIS").Select(p => p.Name));
        Assert.Equal(2, Pantry.UseUp(pantry, "NOPE").Count);
    }

    [Fact]
    public void ByDepartment_FollowsTheWalkingOrder_NamesSorted()
    {
        var pantry = Pantry.Add(Pantry.Add(Pantry.Add([], "Zucchetti", "produce", Monday), "Tee", "drinks", Monday), "Äpfel", "produce", Monday);

        var groups = Pantry.ByDepartment(pantry);

        Assert.Equal(["produce", "drinks"], groups.Select(g => g.Department));
        Assert.Equal(["Äpfel", "Zucchetti"], groups[0].Items.Select(i => i.Name));
    }

    [Fact]
    public void Format_UsesTheCulture()
    {
        Assert.Equal("1,5 l + 2", Pantry.Format([new(1.5, "l"), new(2, null)], CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("", Pantry.Format([], CultureInfo.InvariantCulture));
    }

    [Fact]
    public void TakeStock_AddsWhatIsMissing_AndLeavesTheRestAlone()
    {
        var today = new DateOnly(2026, 12, 25);
        var butter = new PantryItem(ShoppingList.KeyOf("Butter"), "Butter", [new PantryAmount(80, "g")], ShoppingDepartments.Other, today.AddDays(-9));

        var result = Pantry.TakeStock([butter],
            [new("Butter", "250 g", ShoppingDepartments.Other), new("Reis", "1 kg", ShoppingDepartments.Other), new("reis", null, ShoppingDepartments.Other), new("  ", null, "")],
            today);

        Assert.Equal(2, result.Count);
        Assert.Same(butter, result[0]);
        Assert.Equal(("Reis", today, Pantry.FromScan), (result[1].Name, result[1].Added, result[1].Source));
        _ = Assert.Single(result[1].Amounts);
    }
}
