namespace DAOlicious.Data.Tests;

/// <summary>"Was ist aufgebraucht?" after cooking (wish 20b part 2, ADR 0040 point 4).</summary>
public sealed class PantryCookedTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    private static ShoppingEntry Line(string name, double? amount, string? unit) =>
        new(Guid.NewGuid().ToString("N"), name, amount, unit, null, [], false, "r1", "Gratin", false);

    private static PantryItem Row(string name, params PantryAmount[] amounts) =>
        new(ShoppingList.KeyOf(name), name, amounts, "dairy", Monday);

    [Fact]
    public void Used_TakesOutTheSameUnit_AndKeepsTheRest()
    {
        var use = Assert.Single(Pantry.Used([Row("Kartoffeln", new PantryAmount(1000, "g"))], [Line("Kartoffeln", 300, "g")]));

        Assert.Equal([new PantryAmount(300, "g")], use.Taken);
        Assert.Equal([new PantryAmount(700, "g")], use.Left);
        Assert.False(use.Unclear);
        Assert.False(use.UsedUp);
    }

    [Fact]
    public void Used_NeverGoesBelowZero_AndThenTheRowIsUsedUp()
    {
        var use = Assert.Single(Pantry.Used([Row("Hafermilch", new PantryAmount(200, "ml"))], [Line("Hafermilch", 500, "ml")]));

        Assert.Equal([new PantryAmount(200, "ml")], use.Taken);
        Assert.Empty(use.Left);
        Assert.True(use.UsedUp);
    }

    [Theory]
    [InlineData(250, "g", 1, "kg", 0.75)]
    [InlineData(0.5, "kg", 800, "g", 300)]
    [InlineData(2, "dl", 1, "l", 0.8)]
    [InlineData(3, null, 6, null, 3)]
    public void Used_ConvertsGramsAndLitres(double used, string? usedUnit, double have, string? haveUnit, double left)
    {
        var use = Assert.Single(Pantry.Used([Row("Mehl", new PantryAmount(have, haveUnit))], [Line("Mehl", used, usedUnit)]));

        Assert.Equal([new PantryAmount(left, haveUnit)], use.Left);
        Assert.False(use.Unclear);
    }

    [Fact]
    public void Used_AnotherUnitOrNoAmount_IsAskedNotGuessed()
    {
        var uses = Pantry.Used(
            [Row("Butter", new PantryAmount(250, "g")), Row("Zwiebeln"), Row("Rahm", new PantryAmount(2, "dl"))],
            [Line("Butter", 2, "EL"), Line("Zwiebeln", 2, null), Line("Rahm", null, null)]);

        Assert.All(uses, u => Assert.True(u.Unclear));
        Assert.All(uses, u => Assert.Empty(u.Taken));
        Assert.Equal(["BUTTER", "ZWIEBELN", "RAHM"], uses.Select(u => u.Key));
    }

    [Fact]
    public void Used_MatchesTheGeneralNameAndPlurals_LeavesOutStaplesAndOtherItems()
    {
        var pantry = new[] { Row("Basmatireis", new PantryAmount(1, "kg")), Row("Salz"), Row("Tomaten"), Row("Gouda") };

        var uses = Pantry.Used(pantry, [Line("Reis", 200, "g"), Line("Salz", 1, "TL"), Line("Tomate", 2, null), Line("Lauch", 1, null)]);

        Assert.Equal(["Basmatireis", "Tomaten"], uses.Select(u => u.Name));
        Assert.Equal([new PantryAmount(0.8, "kg")], uses[0].Left);
    }

    [Fact]
    public void Used_SumsSeveralLinesOfOneItem_AndCountsEachLineOnce()
    {
        var pantry = new[] { Row("Milch", new PantryAmount(1, "l")), Row("Milch laktosefrei", new PantryAmount(1, "l")) };

        var uses = Pantry.Used(pantry, [Line("Milch", 300, "ml"), Line("Milch", 200, "ml")]);

        var use = Assert.Single(uses);
        Assert.Equal([new PantryAmount(0.5, "l")], use.Taken);
        Assert.Equal([new PantryAmount(0.5, "l")], use.Left);
    }

    [Fact]
    public void Used_EmptyPantryOrNoLines_UsesNothing()
    {
        Assert.Empty(Pantry.Used([], [Line("Milch", 1, "l")]));
        Assert.Empty(Pantry.Used([Row("Milch")], []));
    }

    [Fact]
    public void TakeOut_RemovesUsedUpAndTickedRows_KeepsTheRestOpened()
    {
        var opened = Row("Gouda", new PantryAmount(200, "g")) with { Opened = Monday };
        var pantry = new[] { Row("Kartoffeln", new PantryAmount(1000, "g")), Row("Hafermilch", new PantryAmount(200, "ml")), Row("Zwiebeln"), opened, Row("Lauch") };
        var uses = Pantry.Used(pantry, [Line("Kartoffeln", 300, "g"), Line("Hafermilch", 500, "ml"), Line("Zwiebeln", 2, null), Line("Gouda", 50, "g")]);

        var after = Pantry.TakeOut(pantry, uses, ["ZWIEBELN", "LAUCH"], Thursday);

        Assert.Equal(["Kartoffeln", "Gouda", "Lauch"], after.Select(p => p.Name));
        Assert.Equal([new PantryAmount(700, "g")], after[0].Amounts);
        Assert.Equal(Thursday, after[0].Opened);
        Assert.Equal(Monday, after[1].Opened);
        Assert.Same(pantry[4], after[2]);
    }

    [Fact]
    public void TakeOut_AnUnclearRowNotTicked_StaysAsItIs()
    {
        var pantry = new[] { Row("Butter", new PantryAmount(250, "g")) };
        var uses = Pantry.Used(pantry, [Line("Butter", 2, "EL")]);

        Assert.Same(pantry[0], Assert.Single(Pantry.TakeOut(pantry, uses, [], Thursday)));
    }
}
