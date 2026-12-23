namespace DAOlicious.Domain.Tests;

/// <summary>Ingredient offers "count up to X g as fine" (docs/features/personal-thresholds.md rule 2).</summary>
public sealed class ThresholdFoodOffersTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static CountedMeal Meal(int daysAgo, decimal? grams, bool complaints = false, string food = "Parmesan", FoodLoads loads = FoodLoads.Histamine) =>
        new([new DiaryFood(food, loads, Grams: grams), new DiaryFood("Reis")], complaints, Today.AddDays(-daysAgo));

    private static List<CountedMeal> Meals(params decimal?[] grams) =>
        [.. grams.Select((g, i) => Meal(i + 1, g))];

    private static List<CountedMeal> OfFood(string food, int count) =>
        [.. Enumerable.Range(1, count).Select(i => Meal(i, 20m, food: food))];

    private static IReadOnlyList<ThresholdOffer> Offers(
        IReadOnlyList<CountedMeal> meals, IntoleranceSettings? settings = null, IReadOnlyList<ThresholdDismissal>? dismissed = null, IReadOnlySet<string>? notByAmount = null) =>
        ThresholdSuggestions.For(meals, settings ?? IntoleranceSettings.Default, null, dismissed ?? [], Today, notByAmount);

    [Fact]
    public void FiveMealsWithAKnownAmount_OfferTheMedian_RoundedDown()
    {
        var offer = Assert.Single(Offers(Meals(12m, 30m, 17m, 8m, 25m)));

        Assert.Equal(new ThresholdOffer(FoodTraits.None, 5, "Parmesan", 15, new GramRange(8, 30)), offer);
        Assert.Equal("food:Parmesan", offer.Key);
    }

    [Fact]
    public void LoggedRange_CoversEveryCountedAmount_InWholeGrams()
    {
        var offer = Assert.Single(Offers(Meals(12.4m, 30.2m, 17m, 8.9m, 25m)));

        Assert.Equal(new GramRange(8, 31), offer.Logged);
        Assert.False(offer.Logged!.IsSingle);
    }

    [Fact]
    public void LoggedRange_OfTheSameAmount_IsSingle_AndNeverZero()
    {
        Assert.True(GramRange.Of([20m, 20m, 20m])!.IsSingle);
        Assert.Equal(new GramRange(1, 1), GramRange.Of([0.4m, 0.6m]));
        Assert.Null(GramRange.Of([]));
    }

    [Theory]
    [InlineData(new[] { 7.6, 8.0, 9.0, 3.0, 2.0 }, 7)]
    [InlineData(new[] { 10.0, 12.0, 14.0, 16.0 }, 10)]
    [InlineData(new[] { 10.0, 12.0, 20.0, 30.0 }, 15)] // between the two in the middle: 16
    [InlineData(new[] { 1.0, 1.0, 1.0 }, 1)]
    [InlineData(new[] { 0.4, 0.4, 0.4 }, null)]
    [InlineData(new double[0], null)]
    public void UpTo_IsTheMedian_InStepsOfFive_WholeGramsBelowTen(double[] grams, int? upTo) =>
        Assert.Equal(upTo, ThresholdSuggestions.UpTo([.. grams.Select(g => (decimal)g)]));

    [Fact]
    public void FourMeals_OrUnknownAmounts_AreNotEnough()
    {
        Assert.Empty(Offers(Meals(12m, 30m, 17m, 8m)));
        Assert.Empty(Offers(Meals(12m, 30m, 17m, 8m, null)));
    }

    [Fact]
    public void AnyMealWithComplaints_BlocksTheOffer()
    {
        Assert.Empty(Offers([.. Meals(12m, 30m, 17m, 8m, 25m, 9m), Meal(20, 2m, complaints: true)]));
        Assert.Empty(Offers([.. Meals(12m, 30m, 17m, 8m, 25m, 9m), Meal(20, null, complaints: true)]));
    }

    [Theory]
    [InlineData("klementine", "clementine")]
    [InlineData("klementinen", "clementine")] // "Yes" to a plural lifts the singular too
    public void ComplaintsAfterAnotherSpelling_BlockTheOffer(string tolerated, string complained)
    {
        Assert.NotEmpty(Offers(OfFood(tolerated, 6)));
        Assert.Empty(Offers([.. OfFood(tolerated, 6), Meal(20, 50m, complaints: true, food: complained)]));
    }

    [Fact]
    public void TwoSpellings_CountAsOneFood()
    {
        List<CountedMeal> meals = [.. OfFood("klementine", 3), .. OfFood("clementine", 3)];

        var offer = Assert.Single(Offers(meals));
        Assert.Equal(("klementine", 6), (offer.Food, offer.Tolerated));
        Assert.Empty(Offers(meals, dismissed: [new ThresholdDismissal("food:Clementine", Today, 6)]));
        Assert.Empty(Offers(meals, notByAmount: new HashSet<string> { "clementine" }));
    }

    [Fact]
    public void OnlyFoodsThatCountAgainstThePerson_AreOffered()
    {
        var lactoseOnly = new IntoleranceSettings(false, true, true);
        List<CountedMeal> cheese = [.. Enumerable.Range(1, 5).Select(i => Meal(i, 20m, food: "Sahne", loads: FoodLoads.Lactose))];

        Assert.Empty(Offers(Meals(12m, 30m, 17m, 8m, 25m), lactoseOnly));
        Assert.Equal("Sahne", Assert.Single(Offers(cheese, lactoseOnly)).Food);
        Assert.Empty(Offers([.. Enumerable.Range(1, 5).Select(i => Meal(i, 20m, food: "Reis", loads: FoodLoads.None))]));
    }

    [Fact]
    public void WordsAlreadyOnTheOwnLists_AndAllergenFoods_AreLeftAlone()
    {
        var meals = Meals(12m, 30m, 17m, 8m, 25m);

        Assert.Empty(Offers(meals, IntoleranceSettings.Default with { Tolerated = ["Parmesan"] }));
        Assert.Empty(Offers(meals, IntoleranceSettings.Default with { NotTolerated = ["Parmesan"] }));
        Assert.Empty(Offers(meals, notByAmount: new HashSet<string>(["parmesan"], StringComparer.OrdinalIgnoreCase)));
    }

    [Fact]
    public void TraitOffersComeFirst_AtMostTwoInAll()
    {
        var small = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small };
        List<CountedMeal> meals =
        [
            .. Enumerable.Range(1, 6).Select(i => new CountedMeal(
                [new DiaryFood("Honig", Doses: small), new DiaryFood("Parmesan", FoodLoads.Histamine, Grams: 10m), new DiaryFood("Sahne", FoodLoads.Lactose, Grams: 30m)],
                false, Today.AddDays(-i))),
        ];

        var offers = Offers(meals, IntoleranceSettings.Default with { Avoid = FoodTraits.Fructose, SmallAmountsFine = FoodTraits.None });

        Assert.Equal(ThresholdSuggestions.MaxOffers, offers.Count);
        Assert.Equal(FoodTraits.Fructose, offers[0].Trait);
        Assert.NotNull(offers[1].Food);
    }

    [Fact]
    public void NotNow_HidesTheFoodOffer_UntilLaterAndMoreMeals()
    {
        var meals = Meals(12m, 30m, 17m, 8m, 25m);
        ThresholdDismissal[] dismissed = [new("food:parmesan", Today.AddDays(-2), 5)];

        Assert.Empty(Offers(meals, dismissed: dismissed));
        _ = Assert.Single(Offers(meals, dismissed: [new("food:Parmesan", Today.AddDays(-40), 2)]));
    }

    [Fact]
    public void AFoodOnlyBehindAnOfferedTrait_GetsNoOfferOfItsOwn()
    {
        var small = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small };
        List<CountedMeal> meals = [.. Enumerable.Range(1, 5).Select(i => new CountedMeal([new DiaryFood("Honig", Doses: small, Grams: 2m)], false, Today.AddDays(-i)))];
        var avoids = IntoleranceSettings.Default with { Avoid = FoodTraits.Fructose };

        Assert.Equal(FoodTraits.Fructose, Assert.Single(Offers(meals, avoids)).Trait);
        // "Not now" on the trait does not bring the same honey back as an ingredient offer.
        Assert.Empty(Offers(meals, avoids, [new("Fructose", Today.AddDays(-1), 5)]));
        // Larger amounts give no trait offer, so the honey itself is offered with its amount.
        var large = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Large };
        List<CountedMeal> more = [.. Enumerable.Range(1, 5).Select(i => new CountedMeal([new DiaryFood("Honig", Doses: large, Grams: 20m)], false, Today.AddDays(-i)))];
        Assert.Equal(("Honig", 20), Assert.Single(Offers(more, avoids)) is var o ? (o.Food, o.UpToGrams) : default);
    }

    [Fact]
    public void ComplaintsAfterAMealWithoutTheFood_DoNotBlockIt()
    {
        var other = Meal(9, 50m, complaints: true, food: "Salami");

        Assert.Equal("Parmesan", Assert.Single(Offers([.. Meals(12m, 30m, 17m, 8m, 25m), other])).Food);
    }

    [Fact]
    public void TheSameFoodOnTwoLines_CountsWithItsWholeAmount()
    {
        List<CountedMeal> meals =
        [
            .. Enumerable.Range(1, 5).Select(i => new CountedMeal(
                [new DiaryFood("Parmesan", FoodLoads.Histamine, Grams: 10m), new DiaryFood("parmesan", FoodLoads.Histamine, Grams: 15m)],
                false, Today.AddDays(-i))),
        ];

        Assert.Equal(25, Assert.Single(Offers(meals)).UpToGrams);
    }

    [Fact]
    public void AnAmountOfZero_IsNotAGoodExperience() => Assert.Empty(Offers(Meals(12m, 30m, 17m, 8m, 0m)));

    [Fact]
    public void AFoodWithoutAnyLoad_IsNotOffered_OnlyBecauseThePersonAvoidsATrait()
    {
        List<CountedMeal> potatoes = [.. Enumerable.Range(1, 5).Select(i => Meal(i, 80m, food: "Kartoffel", loads: FoodLoads.None))];

        Assert.Empty(Offers(potatoes, IntoleranceSettings.Default with { Avoid = FoodTraits.Fructose }));
    }

    [Fact]
    public void FoodOffers_MostToleratedFirst_ThenByName()
    {
        Assert.Equal(["Salami", "Parmesan"], Offers([.. OfFood("Parmesan", 5), .. OfFood("Salami", 6)]).Select(o => o.Food));
        Assert.Equal(["Parmesan", "Salami"], Offers([.. OfFood("Salami", 5), .. OfFood("Parmesan", 5)]).Select(o => o.Food));
    }

    [Fact]
    public void WithoutAmounts_TheCallerIsToldWhichArgumentIsMissing() =>
        Assert.Throws<ArgumentNullException>("grams", () => GramRange.Of(null!));
}
