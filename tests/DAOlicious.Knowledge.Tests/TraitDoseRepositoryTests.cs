using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>trait-doses.json (ADR 0028): thresholds and content data, fail-fast parsing.</summary>
public class TraitDoseRepositoryTests
{
    private static readonly TraitDoseRepository Embedded = TraitDoseRepository.LoadEmbedded();

    [Fact]
    public void Embedded_HasThresholdsForEveryDosableTrait()
    {
        Assert.Equal(0.15m, Embedded.Thresholds[FoodTraits.Fructose]);
        Assert.Equal(0.2m, Embedded.Thresholds[FoodTraits.Sorbitol]);
        Assert.Equal(0.15m, Embedded.Thresholds[FoodTraits.Fructans]);
        Assert.Equal(TraitDoseRule.Dosable, Embedded.Thresholds.Keys.Aggregate(FoodTraits.None, (all, t) => all | t));
    }

    [Theory]
    [InlineData("Honig")]
    [InlineData("Äpfel")]
    [InlineData("Birne")]
    public void Embedded_KnowsTheStarterFoods(string name) =>
        Assert.True(Embedded.Lookup(name)!.GramsPer100G[FoodTraits.Fructose] > 0);

    [Theory]
    [InlineData("Apfelsaft")]
    [InlineData("Bio-Honig")]
    [InlineData("Mango")]
    public void Embedded_OtherNames_HaveNoData(string name) => Assert.Null(Embedded.Lookup(name));

    [Fact]
    public void Embedded_HoneyTeaspoon_InFourServings_IsSmall()
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructose | FoodTraits.Honey, new Quantity(1, "TL"), 4, Embedded.Lookup("honig"), Embedded.Thresholds);

        Assert.Equal(DoseClass.Small, classes![FoodTraits.Fructose]);
    }

    [Fact]
    public void Embedded_AppleForTwo_IsLarge()
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructose | FoodTraits.Sorbitol, new Quantity(1, ""), 2, Embedded.Lookup("Apfel"), Embedded.Thresholds);

        Assert.Equal(DoseClass.Large, classes![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown, classes[FoodTraits.Sorbitol]);
    }

    [Theory]
    [InlineData("Knoblauch")]
    [InlineData("Knoblauchzehen")]
    [InlineData("Mehl")]
    [InlineData("Weizenmehl")]
    [InlineData("Weißmehl")]
    public void Embedded_KnowsFructanFoods(string name) =>
        Assert.True(Embedded.Lookup(name)!.GramsPer100G[FoodTraits.Fructans] > 0);

    [Theory]
    [InlineData("Knoblauchpulver")]
    [InlineData("Dinkelmehl")]
    [InlineData("Vollkornmehl")]
    [InlineData("Zwiebel")]
    public void Embedded_OtherFructanSources_HaveNoData(string name) => Assert.Null(Embedded.Lookup(name));

    [Theory]
    [InlineData(1, "EL", "Mehl", 4, DoseClass.Small)] // a sauce thickened for four: 2.5 g flour per serving
    [InlineData(250, "g", "Mehl", 4, DoseClass.Large)] // a dough: 62.5 g flour per serving
    [InlineData(0.5, "Zehe", "Knoblauch", 4, DoseClass.Small)]
    [InlineData(1, "Zehe", "Knoblauch", 6, DoseClass.Small)]
    [InlineData(1, "Zehe", "Knoblauch", 4, DoseClass.Large)]
    [InlineData(2, "", "Knoblauchzehen", 4, DoseClass.Large)]
    [InlineData(1, "", "Knoblauch", 4, DoseClass.Unknown)] // a bare "1 Knoblauch" may be a whole bulb
    [InlineData(1, "Prise", "Mehl", 4, DoseClass.Unknown)]
    public void Embedded_Fructans_PerServing(double amount, string unit, string name, int servings, DoseClass expected)
    {
        var classes = TraitDoseRule.Classify(
            FoodTraits.Fructans | FoodTraits.Gluten, new Quantity((decimal)amount, unit), servings, Embedded.Lookup(name), Embedded.Thresholds);

        Assert.Equal(expected, classes![FoodTraits.Fructans]);
        Assert.False(classes.ContainsKey(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("""{ "thresholds": { "Gluten": 1 } }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0 } }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0.15 }, "foods": [ { "keys": ["x"], "contents": { "Sorbitol": 1 } } ] }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0.15 }, "foods": [ { "keys": ["x"], "units": { "el": 0 } } ] }""")]
    [InlineData("""{ "thresholds": { "Fructose": 0.15 }, "foods": [ { "keys": ["x"] }, { "keys": ["X"] } ] }""")]
    [InlineData("""{ "foods": [ { "contents": {} } ] }""")]
    public void LoadFromJson_RejectsBadData(string json) =>
        Assert.Throws<InvalidOperationException>(() => TraitDoseRepository.LoadFromJson(json));
}
