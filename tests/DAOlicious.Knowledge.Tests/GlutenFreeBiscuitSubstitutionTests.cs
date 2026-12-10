using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Gluten-free biscuits, butter biscuits, ladyfingers and zwieback (backlog gf-biscuit-swap):
/// each fixes gluten and fructans and brings back what its name still says (milk, egg, or
/// "depends on the product" for plain biscuits). Swiss "Guetzli" share the swaps of "Keks".
/// </summary>
public class GlutenFreeBiscuitSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static IntoleranceSettings Avoiding(FoodTraits traits) =>
        new IntoleranceSettings(false, false, true) with { Avoid = traits };

    [Theory]
    [InlineData("Kekse", "Glutenfreie Kekse")]
    [InlineData("Guetzli", "Glutenfreie Kekse")]
    [InlineData("Butterkekse", "Glutenfreie Butterkekse")]
    [InlineData("Butterguetzli", "Glutenfreie Butterkekse")]
    [InlineData("Löffelbiskuits", "Glutenfreie Löffelbiskuits")]
    [InlineData("Zwieback", "Glutenfreier Zwieback")]
    public void GlutenAvoider_GetsTheGlutenFreeProduct(string ingredient, string expected)
    {
        var settings = Avoiding(FoodTraits.Gluten);
        var assessment = Score(ingredient, settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(expected, VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings])?.ToDisplay);
    }

    [Theory]
    [InlineData("Kekse", "Glutenfreie Kekse", FoodTraits.None, FoodTraits.Milk | FoodTraits.Egg | FoodTraits.Soy)]
    [InlineData("Butterkekse", "Glutenfreie Butterkekse", FoodTraits.Milk, FoodTraits.Egg | FoodTraits.Soy)]
    [InlineData("Löffelbiskuits", "Glutenfreie Löffelbiskuits", FoodTraits.Egg, FoodTraits.None)]
    public void Swap_BringsAlongWhatItsNameSays(string ingredient, string swap, FoodTraits contains, FoodTraits may)
    {
        var remaining = RemainingOf(ingredient, swap);

        Assert.Equal(FoodTraits.None, remaining.AnyTraits & (FoodTraits.Gluten | FoodTraits.Fructans));
        Assert.Equal(contains, remaining.Contains & (FoodTraits.Milk | FoodTraits.Egg | FoodTraits.Soy));
        Assert.Equal(may, remaining.MayContain & (FoodTraits.Milk | FoodTraits.Egg | FoodTraits.Soy));
    }

    [Fact]
    public void ButterBiscuits_StayRedForAMilkAllergyWhenOnlyGlutenIsFixed()
    {
        var settings = Avoiding(FoodTraits.Gluten | FoodTraits.Milk);
        var flag = Score("Butterkekse", settings).Flags.Single();

        Assert.Null(VerdictRule.ChooseSubstitution(flag, [settings]));
    }

    private static RecipeAssessment Score(string ingredient, IntoleranceSettings settings)
    {
        var line = new RecipeIngredient("200 g " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        return new RecipeScorer(Kb, Kb).Score([line], settings);
    }

    private static IngredientLoad RemainingOf(string ingredient, string swap)
    {
        var flag = Score(ingredient, Avoiding(FoodTraits.Gluten)).Flags.Single();
        var candidate = flag.Candidates.Single(s => s.ToDisplay == swap);
        Assert.NotNull(candidate.Remaining);
        return candidate.Remaining;
    }
}
