namespace DAOlicious.Domain.Tests;

/// <summary>
/// A meal counts as "without complaints" only on a recorded day: a day with a complaint entry
/// or one confirmed as without complaints. A day without either stays unknown and is not counted.
/// </summary>
public sealed class DiaryNoComplaintsTests
{
    private static readonly TimeSpan Zone = TimeSpan.FromHours(1);
    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 12, 0, 0, Zone);
    private static readonly DiaryFood Cheese = new("Bergkäse", FoodLoads.Histamine);

    private static DiaryEntry Meal(string id, DateTimeOffset at) => new(id, "kim", at, DiaryKind.Meal, Title: "Käsebrot", Foods: [Cheese]);

    private static DiaryEntry Complaint(string id, DateTimeOffset at) =>
        new(id, "kim", at, DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2);

    private static DiaryEntry Fine(string id, DateTimeOffset at) => new(id, "kim", at, DiaryKind.NoComplaints);

    [Fact]
    public void MealOnADayWithoutAnyEntryAboutComplaints_IsNotCounted()
    {
        var meals = DiaryPatterns.FromEntries([Meal("1", Monday)]);

        Assert.Empty(meals);
        Assert.Equal(1, DiaryPatterns.Unknown([Meal("1", Monday)]));
    }

    [Fact]
    public void ConfirmedDay_CountsItsMealsAsWithoutComplaints()
    {
        DiaryEntry[] entries = [Meal("1", Monday), Meal("2", Monday.AddHours(6)), Fine("3", Monday.AddHours(9))];

        var meals = DiaryPatterns.FromEntries(entries);

        Assert.Equal(2, meals.Count);
        Assert.All(meals, m => Assert.False(m.FollowedByComplaints));
        Assert.Equal(0, DiaryPatterns.Unknown(entries));
    }

    [Fact]
    public void ComplaintEntryOnTheDay_MakesTheDayKnown_EvenOutsideTheWindow()
    {
        // Complaints in the morning: the person kept track that day, so the evening meal went well.
        DiaryEntry[] entries = [Complaint("1", Monday.AddHours(-4)), Meal("2", Monday.AddHours(6))];

        var meal = Assert.Single(DiaryPatterns.FromEntries(entries));

        Assert.False(meal.FollowedByComplaints);
    }

    [Fact]
    public void ComplaintsAfterTheMeal_CountOnAnUnconfirmedDay()
    {
        // Complaints after midnight belong to the next day, but they followed the meal.
        DiaryEntry[] entries = [Meal("1", Monday.AddHours(10)), Complaint("2", Monday.AddHours(13))];

        var meal = Assert.Single(DiaryPatterns.FromEntries(entries));

        Assert.True(meal.FollowedByComplaints);
    }

    [Fact]
    public void Confirmation_CoversOnlyItsOwnDay()
    {
        DiaryEntry[] entries = [Meal("1", Monday), Meal("2", Monday.AddDays(1)), Fine("3", Monday.AddDays(1))];

        var meal = Assert.Single(DiaryPatterns.FromEntries(entries));

        Assert.Equal(new DateOnly(2026, 11, 3), meal.On);
        Assert.Equal(1, DiaryPatterns.Unknown(entries));
    }

    [Fact]
    public void Days_FollowTheGivenZone()
    {
        // 23:30 UTC is already the next day in the household's zone.
        var late = new DateTimeOffset(2026, 11, 2, 23, 30, 0, TimeSpan.Zero);
        var zone = TimeSpan.FromHours(1);
        DateOnly Local(DateTimeOffset at)
        {
            return DateOnly.FromDateTime(at.ToOffset(zone).DateTime);
        }

        DiaryEntry[] entries = [Meal("1", late), Fine("2", new DateTimeOffset(2026, 11, 3, 18, 0, 0, zone))];

        Assert.Empty(DiaryPatterns.FromEntries(entries));
        _ = Assert.Single(DiaryPatterns.FromEntries(entries, localDate: Local));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(5, true)]
    public void OnlyMealsOnRecordedDays_CountTowardsAThresholdOffer(int confirmedDays, bool offered)
    {
        // Five cheese meals, none followed by complaints; the offer needs five on recorded days.
        List<DiaryEntry> entries =
        [
            .. Enumerable.Range(0, 5).Select(i => Meal($"m{i}", Monday.AddDays(i)) with { Foods = [Cheese with { Grams = 20m }] }),
            .. Enumerable.Range(0, confirmedDays).Select(i => Fine($"f{i}", Monday.AddDays(i).AddHours(8))),
        ];

        var offers = ThresholdSuggestions.For(
            DiaryPatterns.FromEntries(entries), IntoleranceSettings.Default, null, [], DateOnly.FromDateTime(Monday.AddDays(6).DateTime));

        Assert.Equal(offered, offers.Any(o => o.Food == "Bergkäse"));
    }

    [Fact]
    public void NoComplaints_IsAValidEntry()
    {
        Assert.True(Fine("1", Monday).IsValid);
    }
}
