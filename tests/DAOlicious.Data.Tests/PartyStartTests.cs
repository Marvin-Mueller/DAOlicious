using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Who a day starts with by the week plan and the habit: people join by themselves and never leave by themselves.</summary>
public sealed class PartyStartTests
{
    private static readonly DateOnly Friday = new(2027, 1, 29);
    private static readonly IntoleranceSettings Settings = IntoleranceSettings.Default;
    private static readonly PersonProfile Luca = new("luca", "Luca", Settings);
    private static readonly PersonProfile Robin = new("robin", "Robin", Settings);
    private static readonly PersonProfile Mia = new("mia", "Mia", Settings) { Visitor = true };
    private static readonly PersonProfile Gast = new("gast", "Gast", Settings) { Guest = new GuestVisit("i", Friday) };
    private static readonly PersonProfile[] People = [Luca, Robin, Mia, Gast];
    private static readonly CookingGroup Home = new("g-home", "Haushalt", ["luca", "robin"], IsDefault: true);

    private static PlannedMeal Meal(DateOnly day, string party, MealSlot slot = MealSlot.Dinner, string recipe = "r") =>
        new($"{day}{slot}{party}", day, slot, recipe, "Dish", party);

    /// <summary>A dinner on each of the last Fridays, the latest first.</summary>
    private static List<PlannedMeal> Fridays(params string[] parties) => [.. parties.Select((p, i) => Meal(Friday.AddDays(-7 * (i + 1)), p))];

    private static PartyStart Start(IReadOnlyList<PlannedMeal> plan, string? me = "luca", IReadOnlyList<CookedFor>? cooked = null, CookingGroup[]? groups = null, DateOnly? today = null) =>
        PartyStart.For(Friday, today ?? Friday, me, People, groups ?? [Home], plan, cooked ?? []);

    private static IEnumerable<string> Ids(IEnumerable<PersonProfile> people) => people.Select(p => p.Id);

    [Fact]
    public void NothingStored_IsTheFixedStart()
    {
        var start = Start([]);

        Assert.Equal("g-home", start.Party.Key);
        Assert.Empty(start.Joined);
        Assert.Empty(start.Away);
    }

    [Fact]
    public void VisitorsAndGuestsOfTodaysPlan_Join()
    {
        var start = Start([Meal(Friday, "g-home,mia", MealSlot.Lunch), Meal(Friday, "luca,robin,gast")]);

        Assert.Equal(["luca", "robin", "mia", "gast"], Ids(start.Party.People));
        Assert.All(start.Joined, j => Assert.Equal(PartyReason.Planned, j.Reason));
        Assert.Empty(start.Away);
    }

    [Fact]
    public void ASmallerPlan_NeverDropsAnybody_ButNamesWhoStaysAway()
    {
        var start = Start([Meal(Friday, "luca")]);

        Assert.Equal(["luca", "robin"], Ids(start.Party.People));
        Assert.Equal(["robin"], Ids(start.Away));
    }

    [Fact]
    public void OnlyALunchPlanned_SaysNothingAboutTheEvening()
    {
        Assert.Empty(Start([Meal(Friday, "luca", MealSlot.Lunch), .. Fridays("luca", "luca", "luca")]).Away);
    }

    [Theory]
    [InlineData(true, "g-home,mia", "g-home,mia", "g-home", "g-home,mia")]
    [InlineData(false, "g-home,mia", "g-home", "g-home", "g-home,mia")]
    [InlineData(false, "g-home,mia", "g-home,mia")]
    public void WhoUsuallyComesOnThisWeekday_Joins(bool joins, params string[] fridays)
    {
        var start = Start(Fridays(fridays));

        Assert.Equal(joins, start.Party.People.Contains(Mia));
        Assert.Equal(joins ? [new PartyJoin(Mia, PartyReason.Usual)] : [], start.Joined);
    }

    [Fact]
    public void VisitsLongAgo_AreNoHabit()
    {
        PlannedMeal[] plan = [.. Enumerable.Range(5, 4).Select(n => Meal(Friday.AddDays(-7 * n), "g-home,mia")), .. Enumerable.Range(7, 6).Select(n => Meal(Friday.AddDays(-n), "g-home,mia"))];

        Assert.Empty(Start(plan).Joined);
    }

    [Fact]
    public void DaysStillPlanned_AreNoHabitOfALaterDay()
    {
        List<PlannedMeal> plan = [.. Enumerable.Range(1, 6).Select(n => Meal(Friday.AddDays(-n), "g-home,mia"))];

        Assert.Empty(Start(plan, today: Friday.AddDays(-6)).Joined);
        Assert.Equal(["mia"], Start(plan).Joined.Select(j => j.Person.Id));
    }

    [Fact]
    public void WhoUsuallyStaysAwayOnThisWeekday_IsOnlyNamed()
    {
        var start = Start(Fridays("luca", "g-home", "luca", "luca"));

        Assert.Equal(["luca", "robin"], Ids(start.Party.People));
        Assert.Equal(["robin"], Ids(start.Away));
    }

    [Fact]
    public void AnEveningPlanned_OutranksTheHabit()
    {
        Assert.Empty(Start([Meal(Friday, "g-home"), .. Fridays("g-home,mia", "g-home,mia", "g-home,mia")]).Joined);
    }

    [Fact]
    public void SomebodyWhoStartsAlone_GetsTheOthers_OnceTheyEatTogetherNearlyEveryDay()
    {
        List<PlannedMeal> plan = [.. Enumerable.Range(1, 6).Select(n => Meal(Friday.AddDays(-n), n == 2 ? "luca" : "alle"))];

        var start = Start(plan, groups: []);

        Assert.Equal(PartySelection.AllKey, start.Party.Key);
        Assert.Equal(["robin"], start.Joined.Select(j => j.Person.Id));
    }

    [Fact]
    public void MealsOfOthers_SayNothingAboutSomebodyWhoStartsAlone()
    {
        var start = Start([Meal(Friday, "g-home"), .. Fridays("g-home", "g-home", "g-home")], me: "mia");

        Assert.Equal(["mia"], Ids(start.Party.People));
        Assert.Empty(start.Away);
    }

    [Fact]
    public void WhomItWasCookedFor_CountsInsteadOfThePlan()
    {
        List<PlannedMeal> plan = Fridays("g-home,mia", "g-home,mia", "g-home,mia");
        List<CookedFor> cooked = [new(Friday.AddDays(-7), "r", "g-home")];

        Assert.Empty(Start(plan, cooked: cooked).Joined);
    }

    [Fact]
    public void APastGuestOfOneMeal_IsNoHabit()
    {
        Assert.Empty(Start(Fridays("g-home,gast", "g-home,gast", "g-home,gast")).Joined);
    }

    [Fact]
    public void PeopleAndGroupsThatAreGone_BringNobody()
    {
        var start = Start([Meal(Friday, "weg"), Meal(Friday, "g-weg", MealSlot.Lunch)]);

        Assert.Equal("g-home", start.Party.Key);
        Assert.Empty(start.Away);
    }
}
