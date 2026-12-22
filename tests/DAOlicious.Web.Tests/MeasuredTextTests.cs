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

    /// <summary>The facts as the page shows them, one per line.</summary>
    private static string Lines(MeasuredFacts? facts) =>
        string.Join('\n', [facts!.Title, .. facts.Rows.Select(r => $"{r.Label} {r.Value}")]);

    [Fact]
    public void WithGrams_GivesMilligramsPerServing() =>
        Assert.Equal(
            "Histamin in Rohmilchkäse, pro Portion\ntypisch 0,4 mg\nhöchstens 7,8 mg\nProben 20",
            Lines(De.Measured(Flag(RawMilkCheese, 20m), histamineMatters: true)));

    [Fact]
    public void WithoutGrams_GivesMilligramsPerKilogram() =>
        Assert.Equal(
            "Histamine in raw milk cheese, per kg\ntypically 18 mg\nat most 390 mg\nsamples 20",
            Lines(En.Measured(Flag(RawMilkCheese, null), histamineMatters: true)));

    [Fact]
    public void WithoutMedian_SaysOnAverage()
    {
        var spinach = new MeasuredHistamine("spinach", "SP18", 18, null, 31.77m, 69.71m);

        Assert.Equal("Histamin in Spinat, pro Portion\nim Mittel 3,2 mg\nhöchstens 7,0 mg\nProben 18", Lines(De.Measured(Flag(spinach, 100m), histamineMatters: true)));
    }

    [Fact]
    public void NotDetectedMedian_SaysSo()
    {
        var fish = new MeasuredHistamine("fresh-fish", "CB20", 136, 0m, 0.79m, 36.55m);

        Assert.Equal("Histamin in frischem Fisch, pro Portion\ntypisch nicht nachweisbar\nhöchstens 5,5 mg\nProben 136", Lines(De.Measured(Flag(fish, 150m), histamineMatters: true)));
    }

    [Fact]
    public void Drinks_WithoutGrams_GivePerLitre()
    {
        var wine = new MeasuredHistamine("red-wine", "CB20", 260, 1.9m, 3.81m, 55m);

        Assert.Equal(
            "Histamin in Rotwein, pro Liter\ntypisch 1,9 mg\nhöchstens 55 mg\nProben 260",
            Lines(De.Measured(Flag(wine, null), histamineMatters: true)));
    }

    [Fact]
    public void SparklingWine_WithoutGrams_GivesPerLitre()
    {
        var sekt = new MeasuredHistamine("sparkling-wine", "EFSA-BA", 45, 0.1m, 1m, 9.8m);

        Assert.Equal(
            "Histamin in Schaumwein, pro Liter\ntypisch 0,1 mg\nhöchstens 9,8 mg\nProben 45",
            Lines(De.Measured(Flag(sekt, null), histamineMatters: true)));
    }

    [Fact]
    public void FishSauce_WithoutGrams_GivesPerKg()
    {
        var sauce = new MeasuredHistamine("fish-sauce", "EFSA-BA", 72, 180m, 197m, 758m);

        Assert.Equal(
            "Histamin in Fischsauce, pro kg\ntypisch 180 mg\nhöchstens 758 mg\nProben 72",
            Lines(De.Measured(Flag(sauce, null), histamineMatters: true)));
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
