namespace DAOlicious.Data.Tests;

/// <summary>"Was ist aufgebraucht?" after cooking (docs/features/pantry.md point 4).</summary>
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

    [Theory]
    [InlineData("Laktosefreie Sahne", "Sahne")]
    [InlineData("Sahne", "Laktosefreie Sahne")]
    public void Used_EachFoodTakesFromItsOwnCupboardWhateverTheOrder(string first, string second)
    {
        var uses = Pantry.Used(
            [Row(first, new PantryAmount(200, "g")), Row(second, new PantryAmount(200, "g"))],
            [Line("Sahne", 150, "g"), Line("Laktosefreie Sahne", 50, "g")]);

        Assert.Equal([new PantryAmount(50, "g")], uses.Single(u => u.Name == "Sahne").Left);
        Assert.Equal([new PantryAmount(150, "g")], uses.Single(u => u.Name == "Laktosefreie Sahne").Left);
    }

    [Fact]
    public void Used_SkipsFrozenDishes_EvenWhenTheTitleNamesAnIngredient()
    {
        var dish = new PantryItem(Freezer.Key("r9"), "Kartoffelgratin mit Sahne", [new PantryAmount(3, null)], Freezer.Department, Monday, Source: Freezer.Cooked);
        var pantry = new[] { dish, Row("Sahne", new PantryAmount(2, "dl")) };

        var uses = Pantry.Used(pantry, [Line("Sahne", 1, "dl")]);
        var after = Pantry.TakeOut(pantry, uses, [dish.Key, ShoppingList.KeyOf("Sahne")], Thursday);

        Assert.Equal([ShoppingList.KeyOf("Sahne")], uses.Select(u => u.Key));
        Assert.Equal([dish], after);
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
    public void TakeOut_AnOpenedUnclearRowNotTicked_StaysAsItIs()
    {
        var pantry = new[] { Row("Butter", new PantryAmount(250, "g")) with { Opened = Monday } };
        var uses = Pantry.Used(pantry, [Line("Butter", 2, "EL")]);

        Assert.Same(pantry[0], Assert.Single(Pantry.TakeOut(pantry, uses, [], Thursday)));
    }

    private static RecipeDetail Gratin(Domain.Verdict verdict = Domain.Verdict.Yellow) =>
        new("r", "Gratin", "https://example.org/r", verdict, false,
            [
                new("800 g Kartoffeln", "kartoffel", 800, "g", "Base"),
                new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
            ],
            [new("Sahne", "Supporting", "WellTolerated", [], false, "High",
                new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""), CanonicalName: "sahne")],
            []);

    [Fact]
    public void Cooked_KeepsFractionalPortions_AsTheCookingModeShows()
    {
        // 2.5 portions of a 4-portion recipe: 500 g, not the 600 g of buying for 3.
        var recipe = Gratin();
        var factor = Portions.Factor(4, 2.5);

        var lines = Pantry.Cooked(recipe, factor, AdaptedRecipe.For(recipe, factor));

        Assert.Equal(("Kartoffeln", 500.0), (lines[0].Name, lines[0].Amount!.Value));
        Assert.Equal(("Laktosefreie Sahne", 125.0, "ml"), (lines[1].Name, lines[1].Amount!.Value, lines[1].Unit));
    }

    [Fact]
    public void Cooked_AsWrittenOrRed_TakesTheOriginal()
    {
        var asWritten = Pantry.Cooked(Gratin(), 1, null);
        var red = Gratin(Domain.Verdict.Red);
        var redLines = Pantry.Cooked(red, 1, AdaptedRecipe.For(red));

        Assert.Equal(["Kartoffeln", "Sahne"], asWritten.Select(l => l.Name));
        Assert.Equal(["Kartoffeln", "Sahne"], redLines.Select(l => l.Name));
        var pantry = new[] { Row("Sahne", new PantryAmount(500, "ml")), Row("Laktosefreie Sahne", new PantryAmount(500, "ml")) };
        Assert.Equal(["Sahne"], Pantry.Used(pantry, asWritten).Select(u => u.Name));
    }

    [Fact]
    public void Cooked_APortionTakenOut_UsesBothAmounts()
    {
        var recipe = Gratin();
        var portion = recipe.Flags[0].SuggestedSubstitution! with { Ratio = 2 };

        var lines = Pantry.Cooked(recipe, 1, null, new Dictionary<int, PortionTakenOut> { [1] = new(0.25, portion) });
        var without = Pantry.Cooked(recipe, 1, null, new Dictionary<int, PortionTakenOut> { [1] = new(0.25, null) });

        Assert.Equal([("Kartoffeln", 800.0), ("Sahne", 150.0), ("Laktosefreie Sahne", 100.0)], lines.Select(l => (l.Name, l.Amount!.Value)));
        Assert.Equal([("Kartoffeln", 800.0), ("Sahne", 150.0)], without.Select(l => (l.Name, l.Amount!.Value)));
    }

    [Fact]
    public void Cooked_APortionWithTheCookedForm_UsesTheWholeLine()
    {
        var recipe = Gratin();
        var cooked = recipe.Flags[0].SuggestedSubstitution! with { Cooks = true };

        var lines = Pantry.Cooked(recipe, 1, null, new Dictionary<int, PortionTakenOut> { [1] = new(0.5, cooked) });

        Assert.Equal([("Kartoffeln", 800.0), ("Sahne", 200.0)], lines.Select(l => (l.Name, l.Amount!.Value)));
    }

    [Fact]
    public void TakeOut_AnUnclearRowNotTicked_CountsAsOpened()
    {
        var pantry = new[] { Row("Butter", new PantryAmount(250, "g")) };
        var uses = Pantry.Used(pantry, [Line("Butter", 2, "EL")]);

        var after = Assert.Single(Pantry.TakeOut(pantry, uses, [], Thursday));

        Assert.Equal(pantry[0].Amounts, after.Amounts);
        Assert.Equal(Thursday, after.Opened);
    }

    [Fact]
    public void Used_APieceIsAPlainCount()
    {
        var use = Assert.Single(Pantry.Used([Row("Zucchini", new PantryAmount(3, null))], [Line("Zucchini", 2, "Stück")]));

        Assert.False(use.Unclear);
        Assert.Equal([new PantryAmount(1, null)], use.Left);
    }

    [Fact]
    public void PutBack_ARowALaterDishUsedUp_ComesBackWithWhatThisOneTook()
    {
        Cupboard cupboard = new([Row("Kartoffeln", new PantryAmount(400, "g"))]);
        var first = cupboard.Cook(Line("Kartoffeln", 200, "g"));
        var second = cupboard.Cook(Line("Kartoffeln", 200, "g"));
        Assert.Empty(cupboard.Rows);

        Assert.Empty(Pantry.PutBack(cupboard.Rows, first, Thursday));
        var back = Pantry.PutBack(cupboard.Rows, first, Thursday, On(Thursday, second));

        Assert.Equal([new PantryAmount(200, "g")], Assert.Single(back).Amounts);
        Assert.Equal([new PantryAmount(400, "g")], Assert.Single(Pantry.PutBack(back, second, Thursday)).Amounts);
    }

    [Fact]
    public void PutBack_APackALaterDishUsedToo_StaysOpen()
    {
        Cupboard cupboard = new([Row("Kartoffeln", new PantryAmount(1000, "g"))]);
        var first = cupboard.Cook(Line("Kartoffeln", 200, "g"));
        var second = cupboard.Cook(Line("Kartoffeln", 200, "g"));

        Assert.Equal(Thursday, Assert.Single(Pantry.PutBack(cupboard.Rows, first, Thursday, On(Thursday, second))).Opened);
        Assert.Null(Assert.Single(Pantry.PutBack(cupboard.Rows, first, Thursday)).Opened);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    public void PutBack_InTurn_RestoresTheDayTheRowWasOpened(int? setOn)
    {
        DateOnly? day = setOn is { } date ? new DateOnly(2026, 12, date) : null;
        Cupboard cupboard = new([Row("Kartoffeln", new PantryAmount(400, "g")) with { Opened = day }]);
        var first = cupboard.Cook(Line("Kartoffeln", 200, "g"));
        var second = cupboard.Cook(Line("Kartoffeln", 200, "g"));

        var back = Pantry.PutBack(cupboard.Rows, first, Thursday, On(Thursday, second));
        Assert.Equal(day ?? Thursday, Assert.Single(back).Opened);
        // The undo of the first hands the opening over to the second.
        var handedOver = second.Select(t => t with { Before = t.Before with { Opened = day } }).ToList();
        Assert.Equal(day, Assert.Single(Pantry.PutBack(back, handedOver, Thursday)).Opened);
    }

    [Fact]
    public void Differs_SeesRowsAmountsAndOpenedPacks()
    {
        var row = Row("Mehl", new PantryAmount(500, "g"));

        Assert.False(Pantry.Differs([row], [row with { Amounts = [new PantryAmount(500, "g")] }]));
        Assert.True(Pantry.Differs([row], []));
        Assert.True(Pantry.Differs([row], [Row("Reis", new PantryAmount(500, "g"))]));
        Assert.True(Pantry.Differs([row], [row with { Opened = Thursday }]));
        Assert.True(Pantry.Differs([row], [row with { Amounts = [new PantryAmount(400, "g")] }]));
    }

    [Fact]
    public void TakesAgain_ReadsWhatReallyMoved_AndLeavesTheRestAlone()
    {
        var potatoes = Row("Kartoffeln", new PantryAmount(800, "g"));
        var flour = Row("Mehl", new PantryAmount(500, "g"), new PantryAmount(1, "Pack"));
        var butter = Row("Butter") with { Opened = Monday };
        var cream = Row("Sahne", new PantryAmount(200, "ml"));
        var gone = Row("Lauch", new PantryAmount(1, null));
        PantryTake[] first =
        [
            new(potatoes with { Amounts = [new PantryAmount(1600, "g")] }, [new PantryAmount(800, "g")], Gone: false, Unclear: false),
            new(flour, [new PantryAmount(200, "g")], Gone: false, Unclear: true),
            new(butter, [], Gone: false, Unclear: true),
            new(cream, [], Gone: false, Unclear: true),
            new(gone, gone.Amounts, Gone: true, Unclear: false),
        ];

        var again = Pantry.TakesAgain(
            [potatoes, flour, butter, cream],
            [flour with { Amounts = [new PantryAmount(300, "g"), new PantryAmount(1, "Pack")], Opened = Thursday }, butter, cream],
            first);

        // The last of the potatoes went this time, though the first time some were left.
        Assert.Equal(["Kartoffeln", "Mehl", "Butter"], again.Select(t => t.Before.Name));
        Assert.Equal((true, false), (again[0].Gone, again[0].Unclear));
        Assert.Equal([new PantryAmount(800, "g")], again[0].Taken);
        Assert.Equal([new PantryAmount(200, "g")], again[1].Taken);
        Assert.Equal((false, true), (again[1].Gone, again[1].Unclear));
        Assert.Same(first[2], again[2]);
    }

    [Fact]
    public void Emptied_CoversTheWholeRow_AndOnlyWhatCookingHadLeft()
    {
        var pantry = new[] { Row("Butter", new PantryAmount(1, "Pack")), Row("Kartoffeln", new PantryAmount(1000, "g")) };
        var uses = Pantry.Used(pantry, [Line("Butter", 2, "EL"), Line("Kartoffeln", 200, "g")]);
        var takes = Pantry.Takes(pantry, uses, []);
        var after = Pantry.TakeOut(pantry, uses, [], Thursday);

        var emptied = Pantry.Emptied(after, takes, ["BUTTER", "KARTOFFELN"]);

        Assert.Equal((true, false), (emptied[0].Gone, emptied[0].Unclear));
        Assert.Same(takes[1], emptied[1]);
        var back = Pantry.PutBack([after[1]], emptied, Thursday).Single(p => p.Name == "Butter");
        Assert.Equal([new PantryAmount(1, "Pack")], back.Amounts);
        Assert.Null(back.Opened);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(1000)]
    public void PutBack_ALaterDishOnAnotherDay_OpenedItOnThatDay(int amount)
    {
        Cupboard cupboard = new([Row("Kartoffeln", new PantryAmount(amount, "g"))]);
        var first = cupboard.Cook(Line("Kartoffeln", 200, "g"), Monday);
        var second = cupboard.Cook(Line("Kartoffeln", 200, "g"));

        Assert.Equal(Thursday, Assert.Single(Pantry.PutBack(cupboard.Rows, first, Monday, On(Thursday, second))).Opened);
    }

    /// <summary>A dish that was put back shows its own day on a pack another dish had opened.</summary>
    [Fact]
    public void PutBack_ADayTheDishMovedToItsOwn_GoesBackToTheDayItFound()
    {
        Cupboard cupboard = new([Row("Kartoffeln", new PantryAmount(1000, "g")) with { Opened = Thursday }]);
        var takes = cupboard.Cook(Line("Kartoffeln", 200, "g"), Monday);
        var moved = cupboard.Rows.Select(p => p with { Opened = Monday }).ToList();

        Assert.Equal(Thursday, Assert.Single(Pantry.PutBack(moved, takes, Monday)).Opened);
    }

    /// <summary>The day passes to the earliest dish that found the pack on it, whoever took first.</summary>
    [Fact]
    public void PutBack_TwoDishesFoundThePackOnItsDay_TheEarlierDayCounts()
    {
        Cupboard cupboard = new([Row("Kartoffeln", new PantryAmount(1000, "g"))]);
        var first = cupboard.Cook(Line("Kartoffeln", 200, "g"), Monday);
        var later = cupboard.Cook(Line("Kartoffeln", 200, "g"));
        var between = cupboard.Cook(Line("Kartoffeln", 200, "g"));

        var back = Pantry.PutBack(cupboard.Rows, first, Monday, [.. On(Thursday, later), .. On(Monday.AddDays(1), between)]);

        Assert.Equal(Monday.AddDays(1), Assert.Single(back).Opened);
    }

    /// <summary>A dish put back before an earlier one hands the day to that one, not back to a fresher day it found.</summary>
    [Fact]
    public void PutBack_AnEarlierDishFoundThePackOnItsDay_GetsTheDayInsteadOfAFresherOne()
    {
        Cupboard cupboard = new([Row("Kartoffeln", new PantryAmount(1000, "g")) with { Opened = Thursday }]);
        var takes = cupboard.Cook(Line("Kartoffeln", 200, "g"), Monday);
        cupboard = new([.. cupboard.Rows.Select(p => p with { Opened = Monday })]);
        var between = cupboard.Cook(Line("Kartoffeln", 200, "g"));

        Assert.Equal(Monday.AddDays(1), Assert.Single(Pantry.PutBack(cupboard.Rows, takes, Monday, On(Monday.AddDays(1), between))).Opened);
    }

    private static LaterTake[] On(DateOnly day, IReadOnlyList<PantryTake> takes) => [.. takes.Select(t => new LaterTake(t, day))];

    private sealed class Cupboard(IReadOnlyList<PantryItem> rows)
    {
        public IReadOnlyList<PantryItem> Rows { get; private set; } = rows;

        public IReadOnlyList<PantryTake> Cook(ShoppingEntry line, DateOnly? day = null)
        {
            var uses = Pantry.Used(Rows, [line]);
            var takes = Pantry.Takes(Rows, uses, []);
            Rows = Pantry.TakeOut(Rows, uses, [], day ?? Thursday);
            return takes;
        }
    }

    [Fact]
    public void PutBack_AddsToWhatIsThereNow()
    {
        var pantry = new[] { Row("Kartoffeln", new PantryAmount(1000, "g")), Row("Sahne", new PantryAmount(200, "ml")), Row("Butter") };
        var uses = Pantry.Used(pantry, [Line("Kartoffeln", 800, "g"), Line("Sahne", 200, "ml"), Line("Butter", 2, "EL")]);
        var takes = Pantry.Takes(pantry, uses, []);
        var after = Pantry.TakeOut(pantry, uses, [], Thursday);
        Assert.Equal(["Kartoffeln", "Butter"], after.Select(p => p.Name));

        Assert.Equal(pantry.Select(p => p.Name).Order(), Pantry.PutBack(after, takes, Thursday).Select(p => p.Name).Order());
        var bought = after.Select(p => p.Name == "Kartoffeln" ? p with { Amounts = [new PantryAmount(1700, "g")] } : p).Where(p => p.Name != "Butter").ToList();
        var back = Pantry.PutBack(bought, takes, Thursday);

        // What was bought since stays, and butter somebody removed since does not come back.
        Assert.Equal([new PantryAmount(2500, "g")], back[0].Amounts);
        Assert.Null(back[0].Opened);
        Assert.Equal(["Kartoffeln", "Sahne"], back.Select(p => p.Name));
    }
}
