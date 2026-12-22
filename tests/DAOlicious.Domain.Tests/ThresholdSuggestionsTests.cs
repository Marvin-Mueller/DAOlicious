namespace DAOlicious.Domain.Tests;

/// <summary>Threshold offers from the person's own counts (docs/features/personal-thresholds.md).</summary>
public sealed class ThresholdSuggestionsTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static readonly IntoleranceSettings AvoidsFructose =
        IntoleranceSettings.Default with { Avoid = FoodTraits.Fructose | FoodTraits.Sorbitol };

    private static CountedMeal Meal(int daysAgo, DoseClass dose, bool complaints = false, FoodTraits trait = FoodTraits.Fructose) =>
        new([new DiaryFood("Honig", Doses: new Dictionary<FoodTraits, DoseClass> { [trait] = dose }), new DiaryFood("Reis")], complaints, Today.AddDays(-daysAgo));

    private static List<CountedMeal> Small(int count, FoodTraits trait = FoodTraits.Fructose) =>
        [.. Enumerable.Range(1, count).Select(i => Meal(i, DoseClass.Small, trait: trait))];

    private static IReadOnlyList<ThresholdOffer> Offers(IReadOnlyList<CountedMeal> meals, IntoleranceSettings? settings = null, DietPhase? phase = null, IReadOnlyList<ThresholdDismissal>? dismissed = null) =>
        ThresholdSuggestions.For(meals, settings ?? AvoidsFructose, phase, dismissed ?? [], Today);

    [Fact]
    public void FiveToleratedSmallMeals_GiveAnOffer_FourDoNot()
    {
        Assert.Equal([new ThresholdOffer(FoodTraits.Fructose, 5)], Offers(Small(5)));
        Assert.Empty(Offers(Small(4)));
    }

    [Fact]
    public void OneMealWithComplaints_BlocksTheOffer_WhateverTheAmount()
    {
        Assert.Empty(Offers([.. Small(6), Meal(10, DoseClass.Large, complaints: true)]));
        Assert.Empty(Offers([.. Small(6), Meal(10, DoseClass.Unknown, complaints: true)]));
    }

    [Fact]
    public void LargeOrUnknownAmounts_DoNotCount_ButDoNotBlockEither()
    {
        List<CountedMeal> meals = [.. Small(4), Meal(7, DoseClass.Large), Meal(8, DoseClass.Unknown)];

        Assert.Empty(Offers(meals));
        _ = Assert.Single(Offers([.. meals, Meal(9, DoseClass.Small)]));
    }

    [Fact]
    public void AMealWithASmallAndALargeLine_IsNotOnlySmall()
    {
        var mixed = new CountedMeal(
            [new DiaryFood("Honig", Doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small }),
             new DiaryFood("Apfel", Doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Large })],
            false, Today.AddDays(-1));

        Assert.Empty(Offers([.. Small(4), mixed]));
    }

    [Fact]
    public void MealsOlderThanTheWindow_AndWithoutADay_DoNotCount()
    {
        List<CountedMeal> meals = [.. Small(4), Meal(ThresholdSuggestions.WindowDays + 1, DoseClass.Small), Meal(1, DoseClass.Small) with { On = null }];

        Assert.Empty(Offers(meals));
        _ = Assert.Single(Offers([.. Small(5), Meal(ThresholdSuggestions.WindowDays + 1, DoseClass.Small, complaints: true)]));
    }

    [Fact]
    public void OnlyAvoidedTraitsWithoutSmallAmountsFine_AreOffered()
    {
        Assert.Empty(Offers(Small(5), IntoleranceSettings.Default));
        Assert.Empty(Offers(Small(5), AvoidsFructose with { SmallAmountsFine = FoodTraits.Fructose }));
        Assert.Empty(Offers(Small(5, FoodTraits.Gluten), AvoidsFructose with { Avoid = FoodTraits.Gluten }));
    }

    [Fact]
    public void Fructans_AreOffered_UntilTheirSwitchIsOn()
    {
        var avoidsFructans = IntoleranceSettings.Default with { Avoid = FoodTraits.Fructans | FoodTraits.Gluten };

        Assert.Equal([new ThresholdOffer(FoodTraits.Fructans, 5)], Offers(Small(5, FoodTraits.Fructans), avoidsFructans));
        Assert.Empty(Offers(Small(5, FoodTraits.Fructans), avoidsFructans with { SmallAmountsFine = FoodTraits.Fructans }));
    }

    [Theory]
    [InlineData(DietPhase.Avoidance, 0)]
    [InlineData(DietPhase.Testing, 0)]
    [InlineData(DietPhase.LongTerm, 1)]
    public void NoOffers_DuringAnEliminationPhase(DietPhase phase, int expected) =>
        Assert.Equal(expected, Offers(Small(5), phase: phase).Count);

    [Fact]
    public void ADismissedOffer_ComesBack_OnlyAfter30DaysAndThreeMoreMeals()
    {
        var recent = new ThresholdDismissal("Fructose", Today.AddDays(-10), 5);
        var old = new ThresholdDismissal("Fructose", Today.AddDays(-30), 5);

        Assert.Empty(Offers(Small(9), dismissed: [recent]));
        Assert.Empty(Offers(Small(7), dismissed: [old]));
        _ = Assert.Single(Offers(Small(8), dismissed: [old]));
        _ = Assert.Single(Offers(Small(5), dismissed: [new ThresholdDismissal("Sorbitol", Today, 5)]));
    }

    [Fact]
    public void AtMostTwo_MostToleratedFirst()
    {
        var settings = AvoidsFructose with { Avoid = TraitDoseRule.Dosable };
        var offers = Offers([.. Small(5), .. Small(7, FoodTraits.Sorbitol)], settings);

        Assert.Equal([FoodTraits.Sorbitol, FoodTraits.Fructose], offers.Select(o => o.Trait));
        Assert.True(offers.Count <= ThresholdSuggestions.MaxOffers);
    }

    [Fact]
    public void Dismissals_AreReadFromTheEntries()
    {
        var at = new DateTimeOffset(2026, 12, 1, 20, 0, 0, TimeSpan.FromHours(1));
        DiaryEntry[] entries =
        [
            new("1", "kim", at, DiaryKind.ThresholdDismissed, Title: "Fructose", Count: 6),
            new("2", "kim", at, DiaryKind.Meal, Title: "Reis"),
        ];

        Assert.Equal([new ThresholdDismissal("Fructose", new DateOnly(2026, 12, 1), 6)], ThresholdSuggestions.Dismissals(entries));
    }

    [Fact]
    public void TheWindow_IncludesItsFirstDay_AndToday()
    {
        _ = Assert.Single(Offers([.. Small(4), Meal(ThresholdSuggestions.WindowDays, DoseClass.Small)]));
        _ = Assert.Single(Offers([.. Small(4), Meal(0, DoseClass.Small)]));
        Assert.Empty(Offers([.. Small(4), Meal(-1, DoseClass.Small)]));
    }

    [Fact]
    public void EquallyToleratedTraits_KeepAFixedOrder() =>
        Assert.Equal(
            [FoodTraits.Fructose, FoodTraits.Sorbitol],
            Offers([.. Small(5, FoodTraits.Sorbitol), .. Small(5)]).Select(o => o.Trait));

    [Fact]
    public void TheLatestNotNow_Counts()
    {
        ThresholdDismissal[] dismissed = [new("Fructose", Today.AddDays(-5), 5), new("Fructose", Today.AddDays(-60), 2)];

        Assert.Empty(Offers(Small(9), dismissed: dismissed));
    }
}
