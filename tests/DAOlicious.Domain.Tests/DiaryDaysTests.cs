using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Day marks leave meals out of the hints and threshold offers (docs/plans/diary-cofactors.md).</summary>
public sealed class DiaryDaysTests
{
    private static readonly TimeSpan Zone = TimeSpan.FromHours(1);
    private static readonly DiaryFood Cheese = new("Bergkäse", FoodLoads.Histamine);
    private static readonly DiaryFood Rice = new("Reis");

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(Zone).DateTime);

    private static DateTimeOffset At(int day, int hour) => new(2026, 11, day, hour, 0, 0, Zone);

    private static DiaryEntry Meal(DateTimeOffset at, params DiaryFood[] foods) => new(Guid.NewGuid().ToString("N"), "p", at, DiaryKind.Meal, Title: "Essen", Foods: foods);

    private static DiaryEntry Complaint(DateTimeOffset at) => new(Guid.NewGuid().ToString("N"), "p", at, DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2);

    private static DiaryEntry Mark(int day, DayFactors factors) => new(Guid.NewGuid().ToString("N"), "p", At(day, 12), DiaryKind.DayMark, Factors: factors);

    private static DiaryEntry Good(int day) => new(Guid.NewGuid().ToString("N"), "p", At(day, 21), DiaryKind.NoComplaints);

    [Fact]
    public void A_meal_on_a_marked_day_is_left_out()
    {
        List<DiaryEntry> entries = [Meal(At(3, 12), Cheese), Good(3), Mark(3, DayFactors.Stress), Meal(At(4, 12), Rice), Good(4)];

        var meals = DiaryPatterns.FromEntries(entries, localDate: Day);

        Assert.Equal(new DateOnly(2026, 11, 3), Assert.Single(meals, m => m.Foods.Contains(Cheese)).MarkedDay);
        Assert.Null(Assert.Single(meals, m => m.Foods.Contains(Rice)).MarkedDay);
    }

    [Fact]
    public void A_late_meal_whose_complaint_falls_after_midnight_on_a_marked_day_is_left_out()
    {
        List<DiaryEntry> entries = [Meal(At(3, 22), Cheese), Complaint(At(4, 2)), Mark(4, DayFactors.Alcohol)];

        var meal = Assert.Single(DiaryPatterns.FromEntries(entries, localDate: Day));

        Assert.True(meal.FollowedByComplaints);
        Assert.Equal(new DateOnly(2026, 11, 4), meal.MarkedDay);
    }

    [Fact]
    public void Without_marks_nothing_changes()
    {
        List<DiaryEntry> entries = [Meal(At(3, 12), Cheese), Complaint(At(3, 14))];

        Assert.Null(Assert.Single(DiaryPatterns.FromEntries(entries, localDate: Day)).MarkedDay);
    }

    [Fact]
    public void Count_leaves_marked_meals_out_and_says_how_many()
    {
        var marked = new DateOnly(2026, 11, 3);
        List<CountedMeal> meals =
        [
            .. Enumerable.Range(0, 10).Select(i => new CountedMeal([Rice], i < 3)),
            new([Cheese], true, marked, marked),
            new([Cheese], true, marked, marked),
            new([Cheese], true, marked.AddDays(1), marked.AddDays(1)),
        ];

        var result = DiaryPatterns.Count(meals);

        Assert.Equal(10, result.Meals);
        Assert.Equal(3, result.MealsWithComplaints);
        Assert.Equal(3, result.LeftOut);
        Assert.Equal(2, result.LeftOutDays);
        Assert.DoesNotContain(result.Suspects, h => h.Food == "Bergkäse");
    }

    [Fact]
    public void The_minimums_count_only_the_meals_that_are_left()
    {
        var marked = new DateOnly(2026, 11, 3);
        List<CountedMeal> meals =
        [
            .. Enumerable.Range(0, 9).Select(i => new CountedMeal([Rice], i < 3)),
            new([Rice], false, marked, marked),
        ];

        Assert.False(DiaryPatterns.Count(meals).Enough);
    }

    [Fact]
    public void Threshold_offers_ignore_marked_meals_on_both_sides()
    {
        var today = new DateOnly(2026, 11, 20);
        var settings = IntoleranceSettings.Default with { Avoid = FoodTraits.Fructose };
        var small = new DiaryFood("Apfel", Doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small });
        List<CountedMeal> tolerated = [.. Enumerable.Range(1, 5).Select(i => new CountedMeal([small], false, today.AddDays(-i)))];
        var markedBad = new CountedMeal([small], true, today.AddDays(-6), today.AddDays(-6));
        var markedGood = new CountedMeal([small], false, today.AddDays(-7), today.AddDays(-7));

        _ = Assert.Single(ThresholdSuggestions.For([.. tolerated, markedBad], settings, null, [], today));
        Assert.Empty(ThresholdSuggestions.For([.. tolerated.Take(4), markedGood], settings, null, [], today));
    }

    [Fact]
    public void Marked_keeps_the_newest_mark_of_a_day_and_counts_factors_in_display_order()
    {
        List<DiaryEntry> entries =
        [
            Mark(3, DayFactors.Stress),
            Mark(3, DayFactors.Stress | DayFactors.Period) with { At = At(3, 13) },
            Mark(5, DayFactors.Alcohol | DayFactors.Stress),
        ];

        var marked = DiaryDays.Marked(entries, Day);

        Assert.Equal(DayFactors.Stress | DayFactors.Period, marked[new DateOnly(2026, 11, 3)]);
        Assert.Equal([(DayFactors.Alcohol, 1), (DayFactors.Period, 1), (DayFactors.Stress, 2)], DiaryDays.Counts(marked));
    }

    [Fact]
    public void A_day_mark_needs_a_known_factor()
    {
        Assert.False(new DiaryEntry("a", "p", At(3, 12), DiaryKind.DayMark).IsValid);
        Assert.False(new DiaryEntry("a", "p", At(3, 12), DiaryKind.DayMark, Factors: (DayFactors)(1 << 10)).IsValid);
        Assert.True(Mark(3, DayFactors.Sick).IsValid);
    }

    /// <summary>Stress on days 1-5 with complaints on 4 of them; 6 unmarked good days and one unmarked bad day.</summary>
    private static List<DiaryEntry> StressWeeks() =>
    [
        .. Enumerable.Range(1, 5).Select(d => Mark(d, DayFactors.Stress)),
        .. Enumerable.Range(1, 4).Select(d => Complaint(At(d, 18))),
        Good(5),
        .. Enumerable.Range(10, 6).Select(Good),
        Complaint(At(20, 18)),
    ];

    [Fact]
    public void A_mark_with_complaints_on_most_of_its_days_becomes_a_hint()
    {
        var hint = Assert.Single(DiaryDays.Hints(StressWeeks(), Day));

        Assert.Equal(new DayMarkHint(DayFactors.Stress, 4, 5), hint);
    }

    [Fact]
    public void Marked_days_without_any_entry_about_complaints_do_not_count()
    {
        List<DiaryEntry> entries = [.. StressWeeks(), Mark(25, DayFactors.Stress), Mark(26, DayFactors.Stress)];

        Assert.Equal(5, Assert.Single(DiaryDays.Hints(entries, Day)).Days);
    }

    [Fact]
    public void Fewer_than_three_marked_days_with_complaints_give_no_hint()
    {
        List<DiaryEntry> entries = [Mark(1, DayFactors.Alcohol), Mark(2, DayFactors.Alcohol), Complaint(At(1, 18)), Complaint(At(2, 18)), Good(10)];

        Assert.Empty(DiaryDays.Hints(entries, Day));
    }

    [Fact]
    public void A_mark_no_worse_than_unmarked_days_gives_no_hint()
    {
        // Complaints on every unmarked day too: the mark is not clearly above them.
        List<DiaryEntry> entries =
        [
            .. Enumerable.Range(1, 3).Select(d => Mark(d, DayFactors.Exercise)),
            .. Enumerable.Range(1, 3).Select(d => Complaint(At(d, 18))),
            .. Enumerable.Range(10, 4).Select(d => Complaint(At(d, 18))),
        ];

        Assert.Empty(DiaryDays.Hints(entries, Day));
    }

    [Fact]
    public void Without_marks_there_are_no_mark_hints()
    {
        Assert.Empty(DiaryDays.Hints([Complaint(At(1, 18)), Good(2)], Day));
    }

    [Fact]
    public void Only_day_marks_with_a_factor_mark_a_day()
    {
        List<DiaryEntry> entries = [Mark(3, DayFactors.None), Meal(At(4, 12), Rice) with { Factors = DayFactors.Stress }];

        Assert.Empty(DiaryDays.Marked(entries, Day));
    }

    [Theory]
    [InlineData(4, 4, true)]
    [InlineData(4, 5, false)]
    [InlineData(2, 12, false)]
    public void Only_a_complaint_within_the_window_after_the_meal_leaves_it_out(int day, int hour, bool leftOut)
    {
        List<DiaryEntry> entries = [Complaint(At(day, hour)), Mark(day, DayFactors.Alcohol)];

        var markedDay = DiaryDays.MarkedDayOf(entries, Day)(At(3, 20));

        Assert.Equal(leftOut ? new DateOnly(2026, 11, day) : null, markedDay);
    }

    [Fact]
    public void Three_complaint_days_are_enough_for_a_hint_when_every_known_day_is_marked()
    {
        List<DiaryEntry> entries =
        [
            .. Enumerable.Range(1, 3).Select(d => Mark(d, DayFactors.Period)),
            .. Enumerable.Range(1, 3).Select(d => Complaint(At(d, 18))),
        ];

        Assert.Equal([new DayMarkHint(DayFactors.Period, 3, 3)], DiaryDays.Hints(entries, Day));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void Complaints_on_exactly_half_of_the_marked_days_are_enough_for_a_hint(int markedDays, bool hint)
    {
        List<DiaryEntry> entries =
        [
            .. Enumerable.Range(1, markedDays).Select(d => Mark(d, DayFactors.Exercise)),
            .. Enumerable.Range(1, 3).Select(d => Complaint(At(d, 18))),
            .. Enumerable.Range(4, markedDays - 3).Select(Good),
            Good(20),
        ];

        Assert.Equal(hint, DiaryDays.Hints(entries, Day).Count == 1);
    }
}
