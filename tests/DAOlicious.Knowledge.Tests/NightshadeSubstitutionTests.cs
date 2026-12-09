using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Nightshades that carry a dish (tomato sauce, potatoes, aubergine) get a noticeable swap, so
/// such recipes turn Yellow instead of Red for who avoids nightshades. The swaps fix only the
/// nightshade trait: histamine verdicts stay as they were.
/// </summary>
public class NightshadeSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly IntoleranceSettings Nightshades = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Nightshades };

    [Theory]
    [InlineData("Tomaten", CookingContext.Sauce, "Kürbis (püriert)")]
    [InlineData("Passata", CookingContext.Any, "Kürbis (püriert)")]
    [InlineData("Pelati", CookingContext.Sauce, "Kürbis (püriert)")]
    [InlineData("Kartoffeln", CookingContext.Any, "Süsskartoffel")]
    [InlineData("mehligkochende Kartoffeln", CookingContext.Baking, "Süsskartoffel")]
    [InlineData("Härdöpfel", CookingContext.Any, "Süsskartoffel")]
    [InlineData("Kartoffelpüree", CookingContext.Any, "Knollensellerie (als Püree)")]
    [InlineData("Aubergine", CookingContext.Any, "Zucchini")]
    [InlineData("Melanzane", CookingContext.Any, "Zucchini")]
    public void DishCarryingNightshades_GetASwap(string ingredient, CookingContext context, string expected)
    {
        var swap = Kb.FindAll(ingredient, ingredient, context).FirstOrDefault(s => !s.LabelCheck);

        Assert.NotNull(swap);
        Assert.Equal(expected, swap.ToDisplay);
        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        Assert.Equal(FoodTraits.Nightshades, swap.Fixes!.Traits);
    }

    [Theory]
    [InlineData("Tomaten")]
    [InlineData("Cherrytomaten")]
    [InlineData("Paprikapulver")]
    [InlineData("Süsskartoffeln")]
    public void RawToppingsAndSpices_GetNoVegetableSwap(string ingredient) =>
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.RawTopping),
            s => s.Fixes?.Traits.HasFlag(FoodTraits.Nightshades) == true && !s.LabelCheck);

    [Fact]
    public void TomatoSauce_IsYellowForNightshades()
    {
        var verdict = Score(Nightshades, Sauce());
        Assert.Equal(Verdict.Yellow, verdict.Verdict);
        Assert.Equal("Kürbis (püriert)", verdict.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Potatoes_SkipCeleriacForCeleryAllergy()
    {
        var both = Nightshades with { Avoid = FoodTraits.Nightshades | FoodTraits.Celery };
        var potatoes = new RecipeIngredient("800 g Kartoffeln", "Kartoffeln", null, StructuralRole.Defining, CookingContext.Baking);

        var assessment = Score(both, potatoes);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Süsskartoffel", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Shakshuka_StaysRedForHistamine()
    {
        // The pumpkin swap fixes the nightshade trait only; the tomato's histamine stays.
        var histamine = new IntoleranceSettings(true, false, true) with { Avoid = FoodTraits.Nightshades };
        Assert.Equal(Verdict.Red, Score(histamine, Sauce()).Verdict);
    }

    private static RecipeIngredient Sauce() =>
        new("800 g Tomaten", "Tomaten", null, StructuralRole.Defining, CookingContext.Sauce);

    private static RecipeAssessment Score(IntoleranceSettings settings, RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], settings);
}
