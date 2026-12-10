using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>The measured histamine line under "Why?" (ADR 0075).</summary>
public sealed class MeasuredTextTests
{
    private static readonly Texts De = Texts.For(UiLanguage.German);
    private static readonly Texts En = Texts.For(UiLanguage.English);

    private static readonly MeasuredHistamine RawMilkCheese = new("raw-milk-cheese", "CB20", 20, 18.38m, 59.37m, 389.86m);

    private static FlaggedIngredientDto Flag(MeasuredHistamine? measured, decimal? grams) =>
        new("Parmesan", "garnish", "Avoid", ["HighHistamineContent"], false, "Low", null, Grams: grams, HistamineMeasured: measured);

    [Fact]
    public void WithGrams_GivesMilligramsPerServing() =>
        Assert.Equal(
            "Gemessen in Rohmilchkäse: typisch 0,4 mg, höchstens 7,8 mg Histamin pro Portion (20 Proben).",
            De.Measured(Flag(RawMilkCheese, 20m), histamineMatters: true));

    [Fact]
    public void WithoutGrams_GivesMilligramsPerKilogram() =>
        Assert.Equal(
            "Measured in raw milk cheese: typically 18 mg, at most 390 mg histamine per kg (20 samples).",
            En.Measured(Flag(RawMilkCheese, null), histamineMatters: true));

    [Fact]
    public void WithoutMedian_SaysOnAverage()
    {
        var spinach = new MeasuredHistamine("spinach", "SP18", 18, null, 31.77m, 69.71m);

        Assert.StartsWith("Gemessen in Spinat: im Mittel 3,2 mg,", De.Measured(Flag(spinach, 100m), histamineMatters: true), StringComparison.Ordinal);
    }

    [Fact]
    public void NotDetectedMedian_SaysSo()
    {
        var fish = new MeasuredHistamine("fresh-fish", "CB20", 136, 0m, 0.79m, 36.55m);

        Assert.StartsWith("Gemessen in frischem Fisch: typisch nicht nachweisbar, höchstens 5,5 mg", De.Measured(Flag(fish, 150m), histamineMatters: true), StringComparison.Ordinal);
    }

    [Fact]
    public void Drinks_WithoutGrams_GivePerLitre()
    {
        var wine = new MeasuredHistamine("red-wine", "CB20", 260, 1.9m, 3.81m, 55m);

        Assert.Equal(
            "Gemessen in Rotwein: typisch 1,9 mg, höchstens 55 mg Histamin pro Liter (260 Proben).",
            De.Measured(Flag(wine, null), histamineMatters: true));
    }

    [Fact]
    public void SparklingWine_WithoutGrams_GivesPerLitre()
    {
        var sekt = new MeasuredHistamine("sparkling-wine", "EFSA-BA", 45, 0.1m, 1m, 9.8m);

        Assert.Equal(
            "Gemessen in Schaumwein: typisch 0,1 mg, höchstens 9,8 mg Histamin pro Liter (45 Proben).",
            De.Measured(Flag(sekt, null), histamineMatters: true));
    }

    [Fact]
    public void FishSauce_WithoutGrams_GivesPerKg()
    {
        var sauce = new MeasuredHistamine("fish-sauce", "EFSA-BA", 72, 180m, 197m, 758m);

        Assert.Equal(
            "Gemessen in Fischsauce: typisch 180 mg, höchstens 758 mg Histamin pro kg (72 Proben).",
            De.Measured(Flag(sauce, null), histamineMatters: true));
    }

    [Fact]
    public void HiddenWhenHistamineDoesNotMatter_OrNothingIsMeasured()
    {
        Assert.Null(De.Measured(Flag(RawMilkCheese, 20m), histamineMatters: false));
        Assert.Null(De.Measured(Flag(null, 20m), histamineMatters: true));
        Assert.Null(De.Measured(Flag(RawMilkCheese with { Group = "unknown-group" }, 20m), histamineMatters: true));
    }

    [Theory]
    [InlineData(0.05, "unter 0,1 mg")]
    [InlineData(0.04, "unter 0,1 mg")]
    [InlineData(9.94, "9,9 mg")]
    [InlineData(12.5, "13 mg")]
    [InlineData(9.96, "10 mg")]
    [InlineData(10.2, "10 mg")]
    public void Amount_IsRoundedLikeAnEstimate(double mg, string text) =>
        Assert.Equal(text, MeasuredText.Amount(De, (decimal)mg));
}
