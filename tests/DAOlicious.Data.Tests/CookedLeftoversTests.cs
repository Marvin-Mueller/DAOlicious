namespace DAOlicious.Data.Tests;

public class CookedLeftoversTests
{
    private static readonly DateOnly Friday = new(2026, 12, 25);
    private static readonly PlannedMeal Cooked = new("", Friday, MealSlot.Dinner, "gratin", "Gratin", "alle");

    private static Func<string> Ids()
    {
        var n = 0;
        return () => $"new{++n}";
    }

    private static PlannedMeal Meal(string id, int day, MealSlot slot, string recipe = "suppe") =>
        new(id, Friday.AddDays(day), slot, recipe, recipe, "alle");

    [Fact]
    public void Plan_UnplannedDish_AddsItAsCooked_SoTheRestIsNotBoughtAgain()
    {
        var planned = CookedLeftovers.Plan([], Cooked, Ids());

        Assert.NotNull(planned);
        Assert.Equal((Friday.AddDays(1), MealSlot.Lunch), (planned.Eaten.Day, planned.Eaten.Meal));
        Assert.True(planned.Added[0].Cooked);
        Assert.Equal(planned.Added[0].Id, planned.Eaten.CookedIn);
        Assert.Empty(CookOnce.Cookings([planned.Eaten], planned.Added));
    }

    [Fact]
    public void Plan_PlannedDish_EatsFromIt_AtTheFirstFreeMeal()
    {
        PlannedMeal[] plan = [Meal("a", 0, MealSlot.Dinner, "gratin"), Meal("b", 1, MealSlot.Lunch)];

        var planned = CookedLeftovers.Plan(plan, Cooked, Ids());

        Assert.NotNull(planned);
        var eaten = Assert.Single(planned.Added);
        Assert.Equal((MealSlot.Dinner, "a"), (eaten.Meal, eaten.CookedIn));
        Assert.Equal("a", planned.CookedId);
    }

    [Fact]
    public void Plan_DishPlannedAsARest_CountsTheDishItEatsFromAsCooked()
    {
        PlannedMeal[] plan = [Meal("lunch", 0, MealSlot.Lunch, "gratin"), Meal("dinner", 0, MealSlot.Dinner, "gratin") with { CookedIn = "lunch" }];

        var planned = CookedLeftovers.Plan(plan, Cooked, Ids());

        Assert.Equal(("lunch", "lunch"), (planned?.Eaten.CookedIn, planned?.CookedId));
    }

    [Fact]
    public void Waiting_LaterMealsThatEatFromTheSameCooking_InOrder()
    {
        PlannedMeal[] plan =
        [
            Meal("a", 0, MealSlot.Lunch, "gratin"),
            Meal("sunday", 2, MealSlot.Dinner, "gratin") with { CookedIn = "a" },
            Meal("tonight", 0, MealSlot.Dinner, "gratin") with { CookedIn = "a" },
            Meal("own", 1, MealSlot.Dinner, "gratin"),
        ];

        Assert.Equal(["tonight", "sunday"], Ids(MealSlot.Lunch));
        Assert.Equal(["sunday"], Ids(MealSlot.Dinner));
        Assert.Empty(CookedLeftovers.Waiting(plan, Friday.AddDays(1), MealSlot.Dinner, "gratin"));
        Assert.Empty(CookedLeftovers.Waiting(plan, Friday, MealSlot.Dinner, "suppe"));

        IEnumerable<string> Ids(MealSlot at)
        {
            return CookedLeftovers.Waiting(plan, Friday, at, "gratin").Select(m => m.Id);
        }
    }

    [Fact]
    public void TakeBack_OpensAPlannedDishAgain_WithoutRemovingIt()
    {
        PlannedMeal[] plan = [Meal("a", 0, MealSlot.Dinner, "gratin") with { Cooked = true }, Meal("rest", 2, MealSlot.Lunch, "gratin") with { CookedIn = "a" }];

        var back = Assert.Single(CookedLeftovers.TakeBack(plan, ["rest"], null, "a"));

        Assert.Equal(("a", false), (back.Id, back.Cooked));
    }

    [Theory]
    [InlineData(MealSlot.Breakfast, "lunch")]
    [InlineData(MealSlot.Lunch, "lunch")]
    [InlineData(MealSlot.Dinner, "dinner")]
    public void Of_DishPlannedTwice_TheMealItWasFinishedFor(MealSlot at, string id) =>
        Assert.Equal(id, CookedLeftovers.Of([Meal("dinner", 0, MealSlot.Dinner), Meal("lunch", 0, MealSlot.Lunch)], Friday, at, "suppe")?.Id);

    [Fact]
    public void Of_DishFinishedAfterItsMeal_IsStillThatMeal() =>
        Assert.Equal("lunch", CookedLeftovers.Of([Meal("lunch", 0, MealSlot.Lunch)], Friday, MealSlot.Dinner, "suppe")?.Id);

    [Fact]
    public void Plan_RestIsForThePeopleItWasCookedFor() =>
        Assert.Equal("robin", CookedLeftovers.Plan([Meal("a", 0, MealSlot.Dinner, "gratin")], Cooked with { AudienceKey = "robin" }, Ids())?.Eaten.AudienceKey);

    [Fact]
    public void Plan_MealThatIsOver_IsNoPlace() =>
        Assert.Equal(MealSlot.Dinner, CookedLeftovers.Plan([], Cooked, Ids(), slot => slot == MealSlot.Lunch)?.Eaten.Meal);

    [Fact]
    public void Plan_NextDayFull_FindsNoPlace() =>
        Assert.Null(CookedLeftovers.Plan([Meal("a", 1, MealSlot.Lunch), Meal("b", 1, MealSlot.Dinner, "gratin")], Cooked, Ids()));

    [Theory]
    [InlineData(MealSlot.Dinner, null, MealSlot.Lunch)]
    [InlineData(MealSlot.Lunch, null, MealSlot.Dinner)]
    [InlineData(MealSlot.Dinner, "today", MealSlot.Lunch)]
    [InlineData(MealSlot.Lunch, "today", MealSlot.Dinner)]
    public void Plan_NextDayHasTheDish_AsItsOwnCookingOrARest_TakesTheOtherMeal(MealSlot taken, string? cookedIn, MealSlot free)
    {
        PlannedMeal[] plan = [Meal("today", 0, MealSlot.Dinner, "gratin"), Meal("a", 1, taken, "gratin") with { CookedIn = cookedIn }];

        var planned = CookedLeftovers.Plan(plan, Cooked, Ids());

        Assert.Equal((Friday.AddDays(1), free, "today"), (planned?.Eaten.Day, planned?.Eaten.Meal, planned?.Eaten.CookedIn));
    }

    [Fact]
    public void TakeBack_RemovesWhatWasAdded_ButKeepsADishAnotherMealEatsFrom()
    {
        var added = CookedLeftovers.Plan([], Cooked, Ids())!.Added;
        string[] ids = [.. added.Select(m => m.Id)];

        Assert.Empty(CookedLeftovers.TakeBack(added, ids, null));

        var later = Meal("later", 3, MealSlot.Dinner, "gratin") with { CookedIn = added[0].Id };
        Assert.Equal([added[0].Id, "later"], CookedLeftovers.TakeBack([.. added, later], ids, null).Select(m => m.Id));
    }

    [Fact]
    public void TakeBack_OpensTheFreezerMarkAgain()
    {
        var batch = Meal("a", 0, MealSlot.Dinner, "gratin") with { FreezerPortions = 2, FreezerDone = true };

        Assert.False(Assert.Single(CookedLeftovers.TakeBack([batch], [], "a")).FreezerDone);
    }

    [Theory]
    [InlineData(8, MealSlot.Breakfast)]
    [InlineData(12, MealSlot.Lunch)]
    [InlineData(19, MealSlot.Dinner)]
    [InlineData(1, MealSlot.Dinner)]
    public void SlotAt_TheMealOfThatHour(int hour, MealSlot slot) => Assert.Equal(slot, CookedLeftovers.SlotAt(new TimeOnly(hour, 30)));
}
