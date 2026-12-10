using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Heat state per flag (ADR 0071, pollen stage 2): which kinds of a line cooking removes, and
/// that the scorer carries the line's heat state into the flag only where a pollen kind is.
/// </summary>
public class PollenHeatTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    [Theory]
    [InlineData("2 Äpfel", FoodTraits.BirchPollenFoods)]
    [InlineData("4 Tomaten", FoodTraits.GrassPollenFoods)]
    [InlineData("1 Knollensellerie", FoodTraits.None)]
    [InlineData("3 Rüebli", FoodTraits.None)]
    [InlineData("200 ml Sojadrink", FoodTraits.None)]
    [InlineData("50 g Haselnüsse", FoodTraits.None)]
    public void Line_HeatLabileKinds(string line, FoodTraits labile) =>
        Assert.Equal(labile, Matcher.Match(string.Empty, line).HeatLabile);

    [Fact]
    public void HeatStableFoodInTheSameLine_KeepsTheKindStable() =>
        // Hazelnut brings birch pollen and is heat stable: the apple's birch kind stays.
        Assert.Equal(FoodTraits.None, Matcher.Match(string.Empty, "Apfel-Haselnuss-Füllung").HeatLabile);

    [Theory]
    [InlineData("Äpfel und Nüsse")]
    [InlineData("2 Äpfel, 50 g Nüsse")]
    [InlineData("Apfel-Nuss-Füllung")]
    public void GenericNutsInTheSameLine_KeepBirchStable(string line)
    {
        // Generic nuts may be hazelnut, which brings birch pollen and stays when baked.
        var match = Matcher.Match(string.Empty, line);
        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.BirchPollenFoods));
        Assert.Equal(FoodTraits.None, match.HeatLabile & FoodTraits.BirchPollenFoods);
    }

    [Fact]
    public void Profile_CarriesHeatLabile() =>
        Assert.Equal(FoodTraits.BirchPollenFoods, Kb.LookupProfile("apfel", "2 Äpfel")!.HeatLabile);

    [Fact]
    public void Scorer_StoresHeat_OnAPollenLine()
    {
        var flag = Assert.Single(Scorer.CollectFlags(
            [new RecipeIngredient("2 Äpfel", "apfel", null, StructuralRole.Defining, CookingContext.Baking, HeatState.Heated)]));

        Assert.Equal(HeatState.Heated, flag.Heat);
        Assert.Equal(FoodTraits.BirchPollenFoods, flag.HeatLabile);
        Assert.Equal(FoodTraits.BirchPollenFoods, flag.CookedAway);
    }

    [Fact]
    public void Scorer_DropsHeat_OnALineWithoutPollen()
    {
        var flags = Scorer.CollectFlags(
            [new RecipeIngredient("200 g Butter", "butter", null, StructuralRole.Supporting, CookingContext.Baking, HeatState.Heated)]);

        Assert.All(flags, f => Assert.Equal(HeatState.Unknown, f.Heat));
    }

    [Fact]
    public void AppleCake_IsGreen_ForBirchWithCookedFine_AndAppleMuesliIsNot()
    {
        var cooked = new IntoleranceSettings(false, false, true)
        { Avoid = FoodTraits.BirchPollenFoods, CookedFine = FoodTraits.BirchPollenFoods };

        Assert.Equal(Verdict.Green, Scorer.Score([Apple(HeatState.Heated)], cooked).Verdict);
        Assert.NotEqual(Verdict.Green, Scorer.Score([Apple(HeatState.Unknown)], cooked).Verdict);
    }

    private static RecipeIngredient Apple(HeatState heat) =>
        new("2 Äpfel", "apfel", null, StructuralRole.Defining, CookingContext.Any, heat);

    [Fact]
    public void CelerySoup_StaysFlagged_WithCookedFine()
    {
        var cooked = new IntoleranceSettings(false, false, true)
        { Avoid = FoodTraits.BirchPollenFoods, CookedFine = FoodTraits.BirchPollenFoods };

        Assert.NotEqual(Verdict.Green, Scorer.Score(
            [new RecipeIngredient("1 Knollensellerie", "knollensellerie", null, StructuralRole.Defining, CookingContext.Sauce, HeatState.Heated)],
            cooked).Verdict);
    }
}
