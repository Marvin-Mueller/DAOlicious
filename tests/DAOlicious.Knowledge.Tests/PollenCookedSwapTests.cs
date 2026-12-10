using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Cooked instead of raw (docs/features/pollen-food-fit.md point 6): raw fruit whose birch cross-reaction
/// cooking removes gets its cooked form as a substitute, which helps only people who take it cooked.
/// </summary>
public class PollenCookedSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static readonly IntoleranceSettings Birch =
        new(false, false, true) { Avoid = FoodTraits.BirchPollenFoods };

    private static readonly IntoleranceSettings BirchCooked = Birch with { CookedFine = FoodTraits.BirchPollenFoods };

    [Theory]
    [InlineData("2 Äpfel", "apfel")]
    [InlineData("1 Birne", "birne")]
    [InlineData("200 g Kirschen", "kirsche")]
    [InlineData("4 Aprikosen", "aprikose")]
    [InlineData("2 Pfirsiche", "pfirsich")]
    [InlineData("2 Nektarinen", "nektarinen")]
    [InlineData("500 g Zwetschgen", "zwetschgen")]
    [InlineData("500 g Zwetschen", "zwetschen")]
    [InlineData("500 g Zwetschken", "zwetschken")]
    [InlineData("4 Pflaumen", "pflaume")]
    public void RawFruit_GetsItsCookedForm(string line, string canonical)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, line, CookingContext.Any), s => s.Cooks);

        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        Assert.Equal(FoodTraits.None, swap.Fixes!.RemovedTraits);
    }

    [Theory]
    [InlineData("200 g Apfelmus", "apfelmus")]
    [InlineData("1 Glas Zwetschgenkompott", "zwetschgenkompott")]
    [InlineData("2 cl Kirsch", "kirsch")]
    [InlineData("3 Rüebli", "rüebli")]
    public void CompoundsSpiritsAndHeatStableFoods_GetNoCookedForm(string line, string canonical) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, line, CookingContext.Any), s => s.Cooks);

    [Fact]
    public void AppleMuesli_IsYellow_ForBirchWithCookedFine()
    {
        var result = Scorer.Score([Apple(HeatState.Unknown)], BirchCooked);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.True(Assert.Single(result.Flags).SuggestedSubstitution!.Cooks);
    }

    [Fact]
    public void AppleMuesli_StaysRed_ForStrictBirch() =>
        Assert.Equal(Verdict.Red, Scorer.Score([Apple(HeatState.Unknown)], Birch).Verdict);

    [Fact]
    public void Scorer_DropsTheCookedForm_OnAHeatedLine()
    {
        var flag = Assert.Single(Scorer.CollectFlags([Apple(HeatState.Heated)]));

        Assert.DoesNotContain(flag.Candidates, s => s.Cooks);
    }

    [Fact]
    public void Scorer_DropsTheCookedForm_WhenAHeatStableFoodKeepsTheKind()
    {
        var flag = Assert.Single(Scorer.CollectFlags(
            [new RecipeIngredient("Äpfel und Haselnüsse", "apfel", null, StructuralRole.Supporting, CookingContext.Any, HeatState.Unknown)]));

        Assert.DoesNotContain(flag.Candidates, s => s.Cooks);
    }

    private static RecipeIngredient Apple(HeatState heat) =>
        new("2 Äpfel", "apfel", null, StructuralRole.Defining, CookingContext.Any, heat);
}
