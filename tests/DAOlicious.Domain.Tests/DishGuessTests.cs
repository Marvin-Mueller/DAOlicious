using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>A dish guessed from a photo: what counts as eaten, and the span of its values.</summary>
public sealed class DishGuessTests
{
    private static GuessedFood Food(string name, bool likely = false, decimal? low = 100, decimal? high = 200, decimal? kcal = 100) =>
        new(name, name, likely, low, high, kcal is { } k ? new Nutrients(k, 10, 2, 50, 5, 3, 20, 1) : null);

    private static GuessAnswers Answers(string[]? isIn = null, string[]? isOut = null, PortionSize portion = PortionSize.Normal) =>
        new((isIn ?? []).ToHashSet(), (isOut ?? []).ToHashSet(), portion);

    [Fact]
    public void VisibleFood_CountsUntilItIsTakenOut()
    {
        var pasta = Food("pasta");

        Assert.True(DishGuess.IsConfirmed(pasta, GuessAnswers.None));
        Assert.False(DishGuess.IsOpen(pasta, GuessAnswers.None));
        Assert.False(DishGuess.IsConfirmed(pasta, Answers(isOut: ["pasta"])));
        Assert.False(DishGuess.IsOpen(pasta, Answers(isOut: ["pasta"])));
    }

    [Fact]
    public void LikelyFood_IsOpen_UntilTheAnswer_AndCountsOnlyAfterAYes()
    {
        var cream = Food("rahm", likely: true);

        Assert.True(DishGuess.IsOpen(cream, GuessAnswers.None));
        Assert.False(DishGuess.IsConfirmed(cream, GuessAnswers.None));

        Assert.False(DishGuess.IsOpen(cream, Answers(isIn: ["rahm"])));
        Assert.True(DishGuess.IsConfirmed(cream, Answers(isIn: ["rahm"])));

        Assert.False(DishGuess.IsOpen(cream, Answers(isOut: ["rahm"])));
        Assert.False(DishGuess.IsConfirmed(cream, Answers(isOut: ["rahm"])));
    }

    [Fact]
    public void Nutrition_SpansFromTheConfirmedFoods_ToEverythingStillOpen()
    {
        var guess = DishGuess.Nutrition([Food("pasta"), Food("rahm", likely: true, low: 30, high: 50, kcal: 300)], GuessAnswers.None)!;

        Assert.Equal((100m, 350m), (guess.Values.Estimate!.Low.EnergyKcal, guess.Values.Estimate.High.EnergyKcal));
        Assert.Equal(225m, guess.Values.Values.EnergyKcal);
        Assert.True(guess.Values.Rough);
        Assert.Empty(guess.Uncounted);
    }

    [Theory]
    [InlineData(true, 190, 350)]
    [InlineData(false, 100, 200)]
    public void Nutrition_NarrowsWithAnAnswer(bool inThere, int low, int high)
    {
        string[] rahm = ["rahm"];
        var answers = inThere ? Answers(isIn: rahm) : Answers(isOut: rahm);

        var span = DishGuess.Nutrition([Food("pasta"), Food("rahm", likely: true, low: 30, high: 50, kcal: 300)], answers)!.Values.Estimate!;

        Assert.Equal((low, high), (span.Low.EnergyKcal, span.High.EnergyKcal));
    }

    [Theory]
    [InlineData(PortionSize.Small, 70, 140)]
    [InlineData(PortionSize.Normal, 100, 200)]
    [InlineData(PortionSize.Large, 140, 280)]
    public void Nutrition_FollowsThePortion(PortionSize portion, int low, int high)
    {
        var span = DishGuess.Nutrition([Food("pasta")], Answers(portion: portion))!.Values.Estimate!;

        Assert.Equal((low, high), (span.Low.EnergyKcal, span.High.EnergyKcal));
    }

    [Fact]
    public void Nutrition_RefusesAnUnknownPortion() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DishGuess.Nutrition([Food("pasta")], Answers(portion: (PortionSize)9)));

    [Theory]
    [InlineData(50, true)]
    [InlineData(51, false)]
    public void Nutrition_NeedsFourFifthsOfThePlateInTheFoodTable(int unknownGrams, bool shown)
    {
        var guess = DishGuess.Nutrition([Food("pasta"), Food("yuzu", low: 1, high: unknownGrams, kcal: null)], GuessAnswers.None);

        Assert.Equal(shown, guess is not null);
        if (guess is not null)
        {
            Assert.Equal(["yuzu"], guess.Uncounted);
            Assert.Equal(200m, guess.Values.Estimate!.High.EnergyKcal);
        }
    }

    [Fact]
    public void Nutrition_NamesOpenFoodsWithoutValues_UntilTheyAreRuledOut()
    {
        GuessedFood[] foods = [Food("pasta"), Food("wein", likely: true, low: null, high: null), Food("yuzu", likely: true, kcal: null)];

        Assert.Equal(["wein", "yuzu"], DishGuess.Nutrition(foods, GuessAnswers.None)!.Uncounted);
        Assert.Equal(["yuzu"], DishGuess.Nutrition(foods, Answers(isOut: ["wein"]))!.Uncounted);
    }

    [Fact]
    public void Nutrition_NamesAddedFoodsWithoutGrams_AsNotCounted()
    {
        var guess = DishGuess.Nutrition([Food("pasta"), Food("erbsen", low: null, high: null)], GuessAnswers.None)!;

        Assert.Equal(["erbsen"], guess.Uncounted);
    }

    [Fact]
    public void Nutrition_IsNull_WithoutAnyWeighedFood()
    {
        Assert.Null(DishGuess.Nutrition([], GuessAnswers.None));
        Assert.Null(DishGuess.Nutrition([Food("rahm", likely: true)], GuessAnswers.None));
        Assert.Null(DishGuess.Nutrition([Food("erbsen", low: null, high: null)], GuessAnswers.None));
        Assert.Null(DishGuess.Nutrition([Food("pasta")], Answers(isOut: ["pasta"])));
    }

    [Theory]
    [InlineData(610, 880, 600, 900)]
    [InlineData(600, 900, 600, 900)]
    [InlineData(649, 851, 600, 900)]
    public void ShownEnergy_RoundsOutwards(int low, int high, int shownLow, int shownHigh) =>
        Assert.Equal((shownLow, shownHigh), DishGuess.ShownEnergy(new NutrientSpan(Nutrients.Zero with { EnergyKcal = low }, Nutrients.Zero with { EnergyKcal = high })));
}
