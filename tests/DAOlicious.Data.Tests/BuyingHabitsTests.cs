namespace DAOlicious.Data.Tests;

/// <summary>What counts as bought regularly, and when it is probably running low.</summary>
public sealed class BuyingHabitsTests
{
    private const string Key = "HAFERMILCH";
    private static readonly DateOnly Start = new(2026, 12, 5);

    private static DateOnly Day(int offset) => Start.AddDays(offset);

    private static IReadOnlyList<BuyingHabit> Bought(params int[] days) => Bought(true, days);

    private static IReadOnlyList<BuyingHabit> Bought(bool own, params int[] days) =>
        days.Aggregate<int, IReadOnlyList<BuyingHabit>>([], (all, d) => BuyingHabits.Buy(all, Key, "Hafermilch", "dairy", own, Day(d)));

    private static bool IsDue(IReadOnlyList<BuyingHabit> habits, int day, bool atHome = false, bool staple = false) =>
        BuyingHabits.Due(habits,
            atHome ? [new PantryItem(Key, "Hafermilch", [], "dairy", Start)] : [],
            staple ? [new Staple(Key, "Hafermilch", "dairy")] : [], Day(day)).Count > 0;

    [Theory]
    [InlineData(null, 0, 7, 14)]
    [InlineData(7, 0, 7, 14, 21)]
    [InlineData(7, 0, 6, 14, 21, 27)]
    [InlineData(7, 0, 7, 14, 35, 42)] // one holiday
    [InlineData(null, 0, 7, 14, 35)] // too early to tell a holiday from chance
    [InlineData(null, 0, 3, 24, 30, 52)]
    [InlineData(null, 0, 2, 4, 6, 8)] // on nearly every trip
    [InlineData(null, 0, 90, 180, 270)] // too rare
    [InlineData(14, 0, 40, 41, 80, 94, 108, 122, 136, 150)] // only the last ones count
    public void Rhythm_NeedsSeveralSimilarGaps(int? expected, params int[] days) =>
        Assert.Equal(expected, BuyingHabits.Rhythm(Assert.Single(Bought(days))));

    [Fact]
    public void Buy_OnNeighbouringDays_IsOneTrip()
    {
        var habit = Assert.Single(Bought(0, 1, 7, 6));

        Assert.Equal([Day(0), Day(7)], habit.Bought.Select(p => p.Day));
    }

    [Fact]
    public void Due_ADayBeforeTheUsualGapIsOver_UntilTheHabitHasEnded()
    {
        var weekly = Bought(0, 7, 14, 21);

        Assert.False(IsDue(weekly, 26));
        Assert.True(IsDue(weekly, 27));
        Assert.True(IsDue(weekly, 42));
        Assert.False(IsDue(weekly, 43));
    }

    [Fact]
    public void Due_AtHome_WaitsLonger_ButNotForEver_AndAStapleAtHomeFollowsItsOwnRule()
    {
        var weekly = Bought(0, 7, 14, 21);

        Assert.False(IsDue(weekly, 30, atHome: true));
        Assert.True(IsDue(weekly, 31, atHome: true));
        Assert.False(IsDue(weekly, 31, atHome: true, staple: true));
        Assert.True(IsDue(weekly, 27, staple: true));
    }

    [Fact]
    public void RecipeLines_MakeNoHabit_ButRestartTheWait()
    {
        Assert.Null(BuyingHabits.Rhythm(Assert.Single(Bought(own: false, 0, 7, 14, 21))));

        var weekly = BuyingHabits.Buy(Bought(0, 7, 14, 21), Key, "Hafermilch", "dairy", own: false, Day(25));
        Assert.False(IsDue(weekly, 28));
        Assert.True(IsDue(weekly, 31));
    }

    [Fact]
    public void Decline_WaitsAWholeGap_AndTheSecondInARowStopsIt()
    {
        var once = BuyingHabits.Decline(Bought(0, 7, 14, 21), Key, offered: true, Day(28));
        Assert.False(IsDue(once, 28));
        Assert.True(IsDue(once, 34));
        Assert.True(IsDue(BuyingHabits.Undecline(once, Key, offered: true), 28));

        var twice = BuyingHabits.Decline(once, Key, offered: true, Day(34));
        Assert.False(IsDue(twice, 41));
        Assert.Empty(BuyingHabits.WithStaples(twice, []));
        Assert.True(IsDue(BuyingHabits.Undecline(twice, Key, offered: true), 34));

        // Recipes do not revive it; buying it for its own sake starts from scratch.
        Assert.Same(twice, BuyingHabits.Buy(twice, Key, "Hafermilch", "dairy", own: false, Day(41)));
        var again = Assert.Single(BuyingHabits.Buy(twice, Key, "Hafermilch", "dairy", own: true, Day(41)));
        Assert.Equal((1, 0), (again.Bought.Count, again.Declined));
    }

    [Fact]
    public void Decline_OfALineTypedByHand_OnlyWaits()
    {
        var weekly = Bought(0, 7, 14, 21);
        for (var i = 0; i < 3; i++)
        {
            weekly = BuyingHabits.Decline(weekly, Key, offered: false, Day(28));
        }

        Assert.False(IsDue(weekly, 33));
        Assert.True(IsDue(weekly, 34));
    }

    [Fact]
    public void APurchase_ForgetsAnEarlierDecline_ButARecipeLineDoesNot()
    {
        var once = BuyingHabits.Decline(Bought(0, 7, 14, 21), Key, offered: true, Day(28));

        Assert.Equal(0, Assert.Single(BuyingHabits.Buy(once, Key, "Hafermilch", "dairy", own: true, Day(30))).Declined);
        Assert.Equal(1, Assert.Single(BuyingHabits.Buy(once, Key, "Hafermilch", "dairy", own: false, Day(30))).Declined);
    }

    [Fact]
    public void WithStaples_KeepsTheHouseholdsOwnThreshold()
    {
        Staple[] marked = [new(Key, "Hafermilch", "dairy", new PantryAmount(1, "l"))];

        Assert.Equal(marked, BuyingHabits.WithStaples(Bought(0, 7, 14, 21), marked));
        Assert.Equal("Hafermilch", Assert.Single(BuyingHabits.WithStaples(Bought(0, 7, 14, 21), [])).Name);
        Assert.Empty(BuyingHabits.WithStaples(Bought(0, 7), []));
    }
}
