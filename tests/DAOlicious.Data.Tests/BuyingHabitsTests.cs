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
    public void AStock_LastsAsManyGaps_AndKeepsTheRhythm()
    {
        var stocked = BuyingHabits.Buy(Bought(0, 7, 14, 21), Key, "Hafermilch", "dairy", own: true, Day(28), packs: 4);

        Assert.False(IsDue(stocked, 54));
        Assert.True(IsDue(stocked, 55)); // 28 + 4 weeks, a day before
        var next = BuyingHabits.Buy(stocked, Key, "Hafermilch", "dairy", own: true, Day(56));
        Assert.Equal(7, BuyingHabits.Rhythm(Assert.Single(next)));
        Assert.True(IsDue(next, 62));
        Assert.True(IsDue(BuyingHabits.TakeBack(stocked, Key, Day(28)), 28));
    }

    [Fact]
    public void AStock_BoughtOnTheOfferedDay_KeepsTheRhythmOverManyRounds()
    {
        var habits = Bought(0, 7, 14, 21);
        var day = 21;
        for (var round = 0; round < 8; round++)
        {
            while (!IsDue(habits, day))
            {
                day++;
            }

            habits = BuyingHabits.Offered(habits, [Key], [], Day(day));
            habits = BuyingHabits.Buy(habits, Key, "Hafermilch", "dairy", own: true, Day(day), packs: 3);
            Assert.Equal(7, BuyingHabits.Rhythm(Assert.Single(habits)));
        }
    }

    [Fact]
    public void AStockOnAStock_AddsUp_AndKeepsTheRhythm()
    {
        var habits = Bought(0, 7, 14, 21);
        foreach (var day in (int[])[24, 38, 52])
        {
            habits = BuyingHabits.Buy(habits, Key, "Hafermilch", "dairy", own: true, Day(day), packs: 4);
            Assert.Equal(7, BuyingHabits.Rhythm(Assert.Single(habits)));
        }

        // Used up after 28 days and three times four weeks.
        Assert.False(IsDue(habits, 110));
        Assert.True(IsDue(habits, 111));
        Assert.Equal(7, BuyingHabits.Rhythm(Assert.Single(BuyingHabits.Buy(habits, Key, "Hafermilch", "dairy", own: true, Day(112)))));
    }

    [Theory]
    [InlineData(28, 60, 8)]
    [InlineData(21, 60, 7)] // what was just bought counts
    [InlineData(22, 30, 3)]
    [InlineData(43, 60, null)] // the habit has ended
    public void Ahead_CountsTheGapsThatFit(int day, int days, int? packs) =>
        Assert.Equal(packs, BuyingHabits.Ahead(Assert.Single(Bought(0, 7, 14, 21)), days, Day(day))?.Packs);

    [Fact]
    public void Ahead_LeavesOutWhatAStockStillCovers_AndWhatWasJustTurnedDown()
    {
        var stocked = Assert.Single(BuyingHabits.Buy(Bought(0, 7, 14, 21), Key, "Hafermilch", "dairy", own: true, Day(28), packs: 6));
        // 28 + 6 weeks: nothing more until one usual gap is left, whatever is counted at home.
        Assert.Null(BuyingHabits.Ahead(stocked, 60, Day(28)));
        Assert.Null(BuyingHabits.Ahead(stocked, 60, Day(28), atHome: 1));
        Assert.Null(BuyingHabits.Ahead(stocked, 60, Day(62)));
        Assert.Equal(7, BuyingHabits.Ahead(stocked, 60, Day(63))?.Packs);
        Assert.Equal(5, BuyingHabits.Ahead(stocked, 60, Day(63), atHome: 3)?.Packs); // counted at home: that wins
        Assert.Null(BuyingHabits.Ahead(Assert.Single(BuyingHabits.Decline(Bought(0, 7, 14, 21), Key, offered: false, Day(28))), 60, Day(30)));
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
        Assert.Empty(BuyingHabits.WithStaples(twice, [], Day(34)));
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

        Assert.Equal(marked, BuyingHabits.WithStaples(Bought(0, 7, 14, 21), marked, Day(22)));
        Assert.Equal("Hafermilch", Assert.Single(BuyingHabits.WithStaples(Bought(0, 7, 14, 21), [], Day(42))).Name);
        Assert.Empty(BuyingHabits.WithStaples(Bought(0, 7), [], Day(8)));
        Assert.Empty(BuyingHabits.WithStaples(Bought(0, 7, 14, 21), [], Day(43)));
    }

    [Theory]
    [InlineData(7, false, 0)]
    [InlineData(7, true, 0)]
    [InlineData(14, false, 0)]
    [InlineData(14, true, 0)]
    [InlineData(3, false, 0)]
    [InlineData(7, true, 4)] // still at home by its row, bought on the next weekly trip
    [InlineData(7, false, 1)]
    public void BuyingWhenOffered_KeepsTheRhythm(int rhythm, bool atHome, int daysLater)
    {
        var habits = Bought(0, rhythm, 2 * rhythm, 3 * rhythm);
        PantryItem[] pantry = atHome ? [new PantryItem(Key, "Hafermilch", [], "dairy", Start)] : [];
        var day = 3 * rhythm;
        for (var round = 0; round < 20; round++)
        {
            while (!IsDue(habits, day, atHome))
            {
                day++;
                Assert.True(day < 2000);
            }

            habits = BuyingHabits.Offered(habits, [Key], pantry, Day(day));
            day += daysLater;
            habits = Buy(habits, day);
            Assert.Equal(rhythm, BuyingHabits.Rhythm(Assert.Single(habits)));
        }
    }

    [Fact]
    public void BuyingLongAfterTheOffer_OrBeforeIt_ChangesTheRhythm()
    {
        var slower = Bought(0, 7, 14, 21);
        var faster = slower;
        for (var i = 1; i <= 6; i++)
        {
            slower = Buy(BuyingHabits.Offered(slower, [Key], [], Day((12 * i) + 15)), (12 * i) + 21);
            faster = Buy(faster, (4 * i) + 21);
        }

        Assert.Equal(12, BuyingHabits.Rhythm(Assert.Single(slower)));
        Assert.Equal(4, BuyingHabits.Rhythm(Assert.Single(faster)));
    }

    [Fact]
    public void RecipePurchases_NeverPushOutTheOwnOnes()
    {
        IReadOnlyList<BuyingHabit> habits = [];
        for (var week = 0; week < 12; week++)
        {
            habits = Buy(habits, week * 7);
            habits = Buy(habits, (week * 7) + 4, own: false);
        }

        var habit = Assert.Single(habits);
        Assert.Equal(7, BuyingHabits.Rhythm(habit));
        Assert.Equal(BuyingHabits.KeptPurchases + 1, habit.Bought.Count);
    }

    [Fact]
    public void TakeBack_IsAsBeforeTheTick()
    {
        var declined = BuyingHabits.Decline(Bought(0, 7, 14, 21, 28, 35), Key, offered: true, Day(41));
        Assert.Equal(Assert.Single(declined) with { Last = null }, Assert.Single(BuyingHabits.TakeBack(Buy(declined, 45), Key, Day(45))));

        // A purchase of the same day stays when only a second tick was a mistake.
        var bought = Buy(declined, 45);
        var after = Assert.Single(BuyingHabits.TakeBack(Buy(bought, 45), Key, Day(45)));
        Assert.Equal(Day(45), after.Bought[^1].Day);
    }

    [Fact]
    public void AReceiptOlderThanARefusal_DoesNotUndoIt()
    {
        var once = Buy(BuyingHabits.Decline(Bought(0, 7, 14), Key, offered: true, Day(28)), 21);
        Assert.Equal(1, Assert.Single(once).Declined);
        Assert.False(IsDue(once, 28));
        Assert.True(IsDue(once, 34));

        var twice = BuyingHabits.Decline(once, Key, offered: true, Day(34));
        Assert.Same(twice, Buy(twice, 30));
    }

    [Fact]
    public void Forget_OfATripNotedTwice_LeavesThePurchase()
    {
        // The receipt is dated day 7, the line is ticked the day after: one trip, two notes.
        var ticked = Buy(Buy(Bought(0), 7), 8);

        var withoutReceipt = Assert.Single(BuyingHabits.Forget(ticked, Key, Day(7)));

        Assert.Equal([Day(0), Day(7)], withoutReceipt.Bought.Select(p => p.Day));
        Assert.Equal([Day(0)], Assert.Single(BuyingHabits.Forget([withoutReceipt], Key, Day(7))).Bought.Select(p => p.Day));
    }

    [Fact]
    public void Forget_OfARecipePurchase_KeepsWhatTheOfferMoved()
    {
        var offered = BuyingHabits.Offered(Buy(Bought(0, 7, 14, 21), 24, own: false), [Key], [], Day(34));
        var late = Buy(offered, 40);
        var shift = Assert.Single(late).Bought[^1].Shift;
        Assert.NotEqual(0, shift);

        var forgotten = Assert.Single(BuyingHabits.Forget(late, Key, Day(24)));

        Assert.DoesNotContain(forgotten.Bought, p => p.Day == Day(24));
        Assert.Equal(shift, forgotten.Bought[^1].Shift);
    }

    private static IReadOnlyList<BuyingHabit> Buy(IReadOnlyList<BuyingHabit> habits, int day, bool own = true) =>
        BuyingHabits.Buy(habits, Key, "Hafermilch", "dairy", own, Day(day));
}
