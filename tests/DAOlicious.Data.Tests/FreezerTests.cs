namespace DAOlicious.Data.Tests;

/// <summary>The freezer as pantry rows (docs/features/meal-prep.md point 5): in on cooked, out on eaten, never below zero.</summary>
public sealed class FreezerTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    private static PlannedMeal Meal(DateOnly day, int freezer = 0, bool fromFreezer = false, bool done = false) =>
        new("m1", day, MealSlot.Dinner, "gratin", "Kartoffelgratin", "default", FreezerPortions: freezer, FromFreezer: fromFreezer, FreezerDone: done);

    [Fact]
    public void PutIn_AddsADishRow_InTheFrozenDepartment()
    {
        var item = Assert.Single(Freezer.PutIn([], "gratin", " Kartoffelgratin ", 3, Monday));

        Assert.Equal("dish:gratin", item.Key);
        Assert.Equal("Kartoffelgratin", item.Name);
        Assert.Equal(3, Freezer.Portions(item));
        Assert.Equal(Freezer.Department, item.Department);
        Assert.Equal(Freezer.Cooked, item.Source);
        Assert.Equal(Monday, item.Added);
        Assert.True(Freezer.IsDish(item));
        Assert.Equal("gratin", Freezer.RecipeId(item));
    }

    [Fact]
    public void PutIn_Again_AddsPortions_AndDatesTheRowToday()
    {
        var item = Assert.Single(Freezer.PutIn(Freezer.PutIn([], "gratin", "Kartoffelgratin", 2, Monday), "gratin", "Kartoffelgratin", 3, Thursday));

        Assert.Equal(5, Freezer.Portions(item));
        Assert.Equal(Thursday, item.Added);
    }

    [Theory]
    [InlineData(5, 2, true)]
    [InlineData(7, 4, false)]
    [InlineData(4, 1, true)]
    public void TakeBack_OnTheDayTheyWentIn_LeavesTheOthers_WithTheirDayUnlessMoreCameIn(int there, int left, bool since)
    {
        var item = Assert.Single(Freezer.TakeBack(Freezer.PutIn([], "gratin", "Kartoffelgratin", there, Thursday), "gratin", 3, new FreezerPut(Thursday, 2, Monday)));

        Assert.Equal((left, since ? Monday : Thursday), (Freezer.Portions(item), item.Added));
    }

    [Fact]
    public void TakeBack_AfterTheRowWasFilledAgain_OrIsGone_ChangesNothing()
    {
        var pantry = Freezer.PutIn([], "gratin", "Kartoffelgratin", 3, Thursday);

        Assert.Same(pantry, Freezer.TakeBack(pantry, "gratin", 3, new FreezerPut(Monday)));
        Assert.Empty(Freezer.TakeBack([], "gratin", 3, new FreezerPut(Monday)));
    }

    [Fact]
    public void PutIn_NoPortions_ChangesNothing()
    {
        IReadOnlyList<PantryItem> pantry = [];

        Assert.Same(pantry, Freezer.PutIn(pantry, "gratin", "Kartoffelgratin", 0, Monday));
    }

    [Fact]
    public void TakeOut_LowersPortions_AndRemovesAnEmptyRow_NeverBelowZero()
    {
        var pantry = Freezer.PutIn(Pantry.Add([], "Butter", "dairy", Monday), "gratin", "Kartoffelgratin", 3, Monday);

        var left = Freezer.TakeOut(pantry, "gratin", 2);
        Assert.Equal(1, Freezer.PortionsOf(left, "gratin"));

        var gone = Freezer.TakeOut(left, "gratin", 4);
        Assert.Equal(["BUTTER"], gone.Select(p => p.Key));
        Assert.Equal(0, Freezer.PortionsOf(gone, "gratin"));
    }

    [Fact]
    public void TakeOut_UnknownDish_ChangesNothing()
    {
        var pantry = Freezer.PutIn([], "gratin", "Kartoffelgratin", 3, Monday);

        Assert.Same(pantry, Freezer.TakeOut(pantry, "curry", 1));
        Assert.Same(pantry, Freezer.TakeOut(pantry, "gratin", 0));
    }

    [Fact]
    public void Dishes_OnlyCookedRowsWithPortions_LongestFrozenFirst()
    {
        var pantry = Freezer.PutIn(Freezer.PutIn(Pantry.Add([], "Butter", "dairy", Monday), "curry", "Curry", 2, Thursday), "gratin", "Kartoffelgratin", 1, Monday);

        Assert.Equal(["gratin", "curry"], Freezer.Dishes(pantry).Select(Freezer.RecipeId));
        Assert.False(Freezer.IsDish(pantry[0]));
    }

    [Fact]
    public void CanPutIn_OnlyABatchWithPortions_FromItsCookingDay_Once()
    {
        Assert.False(Freezer.CanPutIn(Meal(Thursday, freezer: 2), Monday));
        Assert.True(Freezer.CanPutIn(Meal(Monday, freezer: 2), Monday));
        Assert.True(Freezer.CanPutIn(Meal(Monday, freezer: 2), Thursday));
        Assert.False(Freezer.CanPutIn(Meal(Monday, freezer: 2, done: true), Monday));
        Assert.False(Freezer.CanPutIn(Meal(Monday), Monday));
    }

    [Fact]
    public void CanTakeOut_FromTheEveningBefore_Once()
    {
        Assert.False(Freezer.CanTakeOut(Meal(Thursday, fromFreezer: true), Monday));
        Assert.True(Freezer.CanTakeOut(Meal(Thursday, fromFreezer: true), Thursday.AddDays(-1)));
        Assert.False(Freezer.CanTakeOut(Meal(Thursday, fromFreezer: true, done: true), Thursday));
        Assert.False(Freezer.CanTakeOut(Meal(Thursday), Thursday));
    }

    [Fact]
    public void MarkDone_ReturnsACopy()
    {
        IReadOnlyList<PlannedMeal> plan = [Meal(Monday, freezer: 2)];

        var marked = Freezer.MarkDone(plan, "m1");

        Assert.NotSame(plan, marked);
        Assert.True(Assert.Single(marked).FreezerDone);
        Assert.False(plan[0].FreezerDone);
    }

    [Fact]
    public void FromFreezer_IsNotCooked_NorABatchSource()
    {
        var frozen = Meal(Monday, fromFreezer: true);
        var next = new PlannedMeal("m2", Monday.AddDays(1), MealSlot.Dinner, "gratin", "Kartoffelgratin", "default", Leftovers: true);
        PlannedMeal[] plan = [frozen, next];

        Assert.Equal(["m2"], CookOnce.Cookings(plan, plan).Select(c => c.Meal.Id));
        Assert.Empty(CookOnce.CookedIn(plan));
        Assert.False(MealPrep.CanCookAhead(frozen, CookOnce.CookedIn(plan), Monday));
        Assert.Empty(Leftovers.Roles(plan, _ => true));
    }
}
