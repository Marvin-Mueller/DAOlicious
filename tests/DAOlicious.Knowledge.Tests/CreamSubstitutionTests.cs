using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Cream gets a plant-based substitute wherever plant cooking creams work: in sauces and in the
/// oven (gratin, casserole). Whipped or raw cream gets none of them, they do not whip.
/// </summary>
public class CreamSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static IEnumerable<string> PlantSubstitutes(string ingredient, CookingContext context) =>
        Kb.FindAll(ingredient, ingredient, context)
            .Where(s => s.Fixes?.Traits.HasFlag(FoodTraits.Milk) == true)
            .Select(s => s.ToDisplay);

    [Theory]
    [InlineData("sahne", CookingContext.Baking)]
    [InlineData("sahne", CookingContext.Sauce)]
    [InlineData("rahm", CookingContext.Baking)]
    [InlineData("vollrahm", CookingContext.Baking)]
    public void Cream_GetsOatCookingCream_InSaucesAndTheOven(string ingredient, CookingContext context) =>
        Assert.Contains("Hafer-Kochcreme", PlantSubstitutes(ingredient, context));

    [Fact]
    public void Cream_InTheOven_AlsoOffersSoy_ForPeopleWhoAvoidGluten() =>
        Assert.Contains("Soja-Kochcreme", PlantSubstitutes("sahne", CookingContext.Baking));

    [Fact]
    public void WhippedCream_GetsNoCookingCream() =>
        Assert.DoesNotContain(PlantSubstitutes("sahne", CookingContext.RawTopping), s => s.EndsWith("Kochcreme", StringComparison.Ordinal));
}
