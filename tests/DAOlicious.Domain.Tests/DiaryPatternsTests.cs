namespace DAOlicious.Domain.Tests;

/// <summary>Pattern hints of the food diary: plain counting with minimum numbers (ADR 0025).</summary>
public sealed class DiaryPatternsTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 1, 12, 0, 0, TimeSpan.FromHours(1));
    private static readonly DiaryFood Tomato = new("Tomate", FoodLoads.Liberator);
    private static readonly DiaryFood Cheese = new("Bergkäse", FoodLoads.Histamine);
    private static readonly DiaryFood Rice = new("Reis");

    private static CountedMeal Meal(bool complaints, params DiaryFood[] foods) => new(foods, complaints);

    [Fact]
    public void TooFewEntries_GiveNoHints_ButTheCounts()
    {
        var result = DiaryPatterns.Count([Meal(true, Tomato), Meal(true, Tomato), Meal(false, Rice)]);

        Assert.False(result.Enough);
        Assert.Equal((3, 2), (result.Meals, result.MealsWithComplaints));
        Assert.Empty(result.Suspects);
    }

    [Fact]
    public void FoodsAndLoads_BeforeComplaints_AreSuspects_RiceIsFine()
    {
        List<CountedMeal> meals =
        [
            Meal(true, Tomato, Rice), Meal(true, Tomato), Meal(true, Cheese, Tomato), Meal(false, Tomato),
            Meal(false, Rice), Meal(false, Rice), Meal(false, Rice, Cheese), Meal(false, Rice), Meal(false), Meal(false),
        ];

        var result = DiaryPatterns.Count(meals);

        Assert.True(result.Enough);
        Assert.Equal(
            [new DiaryHint(null, FoodLoads.Liberator, 3, 4), new DiaryHint("Tomate", FoodLoads.None, 3, 4)],
            result.Suspects);
        Assert.DoesNotContain(result.Suspects, h => h.Food == "Bergkäse");
        Assert.Empty(result.Fine);
    }

    [Fact]
    public void Fine_NeedsEnoughMealsWithoutAnyComplaints()
    {
        List<CountedMeal> meals =
        [
            Meal(true, Tomato), Meal(true, Tomato), Meal(true, Tomato),
            Meal(false, Rice), Meal(false, Rice), Meal(false, Rice), Meal(false, Rice), Meal(false, Cheese), Meal(false), Meal(false),
        ];

        var fine = DiaryPatterns.Count(meals).Fine;

        Assert.Equal([new DiaryHint("Reis", FoodLoads.None, 0, 4)], fine);
    }

    [Fact]
    public void Common_ButNotMoreOftenThanUsual_IsNoSuspect()
    {
        // Complaints after 6 of 10 meals; rice was in all of them: no lift, no hint.
        var meals = Enumerable.Range(0, 10).Select(i => Meal(i < 6, Rice)).ToList();

        Assert.Empty(DiaryPatterns.Count(meals).Suspects);
    }

    [Fact]
    public void FromEntries_CountsComplaintsWithinTheWindow()
    {
        DiaryEntry[] entries =
        [
            new("1", "kim", Start, DiaryKind.Meal, Title: "Pizza", Foods: [Tomato]),
            new("2", "kim", Start.AddHours(3), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2),
            new("3", "kim", Start.AddDays(1), DiaryKind.Meal, Title: "Reis mit Tomate"),
            new("4", "kim", Start.AddDays(1).Add(DiaryPatterns.Window).AddMinutes(1), DiaryKind.Complaint, Complaints: Complaints.Skin, Strength: 1),
        ];

        var known = new Dictionary<string, FoodLoads>(StringComparer.OrdinalIgnoreCase) { ["Reis"] = FoodLoads.None, ["Tomate"] = FoodLoads.Liberator };
        var meals = DiaryPatterns.FromEntries(entries, text => DiaryPatterns.FoodsOfText(text, known));

        Assert.Equal(2, meals.Count);
        Assert.True(meals[0].FollowedByComplaints);
        Assert.False(meals[1].FollowedByComplaints);
        Assert.Equal([new DiaryFood("Reis"), new DiaryFood("Tomate", FoodLoads.Liberator)], meals[1].Foods);
    }

    [Fact]
    public void Rates_AreTheShareOfMeals_AndZeroWithoutMeals()
    {
        Assert.Equal(0.75, new DiaryHint("Tomate", FoodLoads.None, 3, 4).Rate);
        Assert.Equal(0, new DiaryHint("Tomate", FoodLoads.None, 0, 0).Rate);
        Assert.Equal(0.3, new DiaryPatternResult(10, 3, true, [], []).BaseRate, 10);
        Assert.Equal(0, new DiaryPatternResult(0, 0, false, [], []).BaseRate);
    }

    [Fact]
    public void Window_IncludesBothEnds()
    {
        DiaryEntry[] entries =
        [
            new("1", "kim", Start, DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 1),
            new("2", "kim", Start.AddDays(1).Add(DiaryPatterns.Window), DiaryKind.Complaint, Complaints: Complaints.Skin, Strength: 1),
        ];
        var after = DiaryPatterns.ComplaintsAfter(entries);

        Assert.True(after(Start));
        Assert.True(after(Start.AddDays(1)));
        Assert.False(after(Start.AddMinutes(1)));
    }

    [Fact]
    public void FromEntries_UsesTheHouseholdsDay()
    {
        DiaryEntry[] entries =
        [
            new("1", "kim", Start, DiaryKind.Meal, Title: "Pizza", Foods: [Tomato]),
            new("2", "kim", Start.AddHours(1), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 1),
        ];
        var shifted = DateOnly.FromDateTime(Start.DateTime).AddDays(1);

        var meal = Assert.Single(DiaryPatterns.FromEntries(entries, localDate: _ => shifted));

        Assert.Equal(shifted, meal.On);
    }

    [Fact]
    public void TwoFoodsWithTheSameLoad_CountTheLoadOnce()
    {
        var salami = new DiaryFood("Salami", FoodLoads.Histamine);
        List<CountedMeal> meals =
        [
            Meal(true, Cheese, salami), Meal(true, Cheese, salami), Meal(true, Cheese, salami),
            .. Enumerable.Range(0, 7).Select(_ => Meal(false, Rice)),
        ];

        var result = DiaryPatterns.Count(meals);

        Assert.Contains(new DiaryHint(null, FoodLoads.Histamine, 3, 3), result.Suspects);
    }

    [Fact]
    public void Suspect_AtExactlyTheThreshold_Counts()
    {
        // Base rate 3 of 12 = 0.25, so a food needs half of its meals: tomato has 3 of 6.
        List<CountedMeal> meals =
        [
            Meal(true, Rice, Tomato), Meal(true, Rice, Tomato), Meal(true, Rice, Tomato),
            Meal(false, Tomato), Meal(false, Tomato), Meal(false, Tomato),
            .. Enumerable.Range(0, 6).Select(_ => Meal(false)),
        ];

        var suspects = DiaryPatterns.Count(meals).Suspects;

        Assert.Contains(suspects, h => h.Food == "Tomate");
        Assert.Contains(suspects, h => h.Food == "Reis");
    }

    [Fact]
    public void Suspects_ComeByRateThenCount_FineByMeals()
    {
        var bread = new DiaryFood("Brot");
        var apple = new DiaryFood("Apfel");
        var oats = new DiaryFood("Hafer");
        List<CountedMeal> meals =
        [
            Meal(true, Tomato, Rice), Meal(true, Tomato, Rice), Meal(true, Tomato, Rice), Meal(false, Rice),
            Meal(true, Cheese), Meal(true, Cheese), Meal(true, Cheese), Meal(true, Cheese), Meal(false, Cheese),
            Meal(false, bread), Meal(false, bread), Meal(false, bread), Meal(false, bread),
            Meal(false, apple), Meal(false, apple), Meal(false, apple), Meal(false, apple), Meal(false, apple),
            Meal(false, oats), Meal(false, oats), Meal(false, oats), Meal(false, oats), Meal(false, oats), Meal(false, oats),
            .. Enumerable.Range(0, 16).Select(_ => Meal(false)),
        ];

        var result = DiaryPatterns.Count(meals);

        Assert.Equal(["Tomate", "Bergkäse", "Reis"], result.Suspects.Where(h => h.Food is not null).Select(h => h.Food));
        Assert.Equal(["Hafer", "Apfel", "Brot"], result.Fine.Select(h => h.Food));
    }

    [Fact]
    public void FoodsOfText_TrimsWordsAroundSeparators()
    {
        var known = new Dictionary<string, FoodLoads>(StringComparer.OrdinalIgnoreCase) { ["Reis"] = FoodLoads.None };

        Assert.Equal([new DiaryFood("Reis")], DiaryPatterns.FoodsOfText("viel Reis\t,Salat", known));
    }
}
