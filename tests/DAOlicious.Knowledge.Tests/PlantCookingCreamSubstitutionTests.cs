using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Schmand and crème fraîche in sauces and bakes get a plant cooking cream for a milk allergy or
/// a vegan person, as sour cream already does (schmand-plant-swap, sources.md PCC). The swap
/// fixes Milk and Lactose only, never Histamine; soy yoghurt stays the raw-topping swap.
/// </summary>
public class PlantCookingCreamSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static List<Substitution> MilkFree(string ingredient, CookingContext context) =>
        [.. Kb.FindAll(ingredient, ingredient, context)
            .Where(s => s.Fixes?.Traits.HasFlag(FoodTraits.Milk) == true && s.Fixes.Lactose)];

    [Theory]
    [InlineData("schmand", CookingContext.Sauce)]
    [InlineData("schmand", CookingContext.Baking)]
    [InlineData("crème fraîche", CookingContext.Sauce)]
    [InlineData("crème fraîche", CookingContext.Baking)]
    [InlineData("creme fraiche", CookingContext.Baking)]
    public void SauceAndBake_GetPlantCookingCreams(string ingredient, CookingContext context)
    {
        var swaps = MilkFree(ingredient, context).ConvertAll(s => s.ToDisplay);
        Assert.Contains("Hafer-Kochcreme", swaps);
        Assert.Contains("Soja-Kochcreme", swaps);
    }

    [Theory]
    [InlineData("schmand", CookingContext.Sauce)]
    [InlineData("schmand", CookingContext.Baking)]
    [InlineData("crème fraîche", CookingContext.Sauce)]
    [InlineData("crème fraîche", CookingContext.Baking)]
    public void CookingCream_NeverClaimsToFixHistamine(string ingredient, CookingContext context) =>
        Assert.All(MilkFree(ingredient, context).Where(s => s.ToDisplay.EndsWith("Kochcreme", StringComparison.Ordinal)),
            s => Assert.False(s.Fixes!.Histamine));

    [Fact]
    public void SoyYoghurt_StaysARawToppingSwap() =>
        Assert.DoesNotContain("Sojajoghurt (natur)", MilkFree("schmand", CookingContext.Baking).Select(s => s.ToDisplay));
}
