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
}
