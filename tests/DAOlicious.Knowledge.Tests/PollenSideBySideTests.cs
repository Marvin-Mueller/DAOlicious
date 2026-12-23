using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A pollen cross-reaction belongs to the food itself, so a swap takes only its own food's kinds
/// away: the other food of the line ("Sellerie in Haselnüssen") still cross-reacts.
/// </summary>
public class PollenSideBySideTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Sellerie in Haselnüssen")]
    [InlineData("Sellerie und Haselnüsse")]
    [InlineData("Haselnüsse und Sellerie")]
    [InlineData("Äpfel mit Haselnüssen")]
    [InlineData("Äpfel, gefüllt mit Haselnüssen")]
    public void NutSwap_KeepsThePollenFoodNextToIt(string ingredient)
    {
        Assert.Null(Swap(ingredient, FoodTraits.BirchPollenFoods));
        Assert.Null(Swap(ingredient, FoodTraits.BirchPollenFoods | FoodTraits.Hazelnut));
        Assert.NotNull(Swap(ingredient, FoodTraits.Hazelnut));
    }

    /// <summary>The celery cross-reacts with birch and mugwort, not with grass pollen like the peanut butter.</summary>
    [Fact]
    public void OnlyTheKindsOfTheOtherFoodStay()
    {
        Assert.NotNull(Swap("Sellerie und Erdnussbutter", FoodTraits.GrassPollenFoods));
        Assert.Null(Swap("Sellerie und Erdnussbutter", FoodTraits.BirchPollenFoods));
    }

    [Theory]
    [InlineData("Haselnüsse")]
    [InlineData("Haselnüsse in Butter")]
    [InlineData("Haselnüsse und Zucker")]
    [InlineData("Kartoffeln mit Haselnüssen")]
    public void NutSwap_StaysWhereNoOtherFoodCrossReacts(string ingredient) =>
        Assert.NotNull(Swap(ingredient, FoodTraits.BirchPollenFoods));

    private static Substitution? Swap(string ingredient, FoodTraits avoid)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient("4 " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        return VerdictRule.ChooseSubstitution(new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single(), [settings]);
    }
}
