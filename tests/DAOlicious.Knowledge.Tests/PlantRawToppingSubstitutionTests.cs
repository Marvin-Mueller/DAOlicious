using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Mascarpone, ricotta, feta and sour cream as a raw topping get a plant swap for a milk allergy
/// or a vegan person (plant-raw-dairy-swaps, sources.md DFS). The swap fixes Milk and Lactose
/// only, never Histamine, and is offered only for the raw topping.
/// </summary>
public class PlantRawToppingSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static List<Substitution> MilkFree(string ingredient, CookingContext context) =>
        [.. Kb.FindAll(ingredient, ingredient, context)
            .Where(s => s.Fixes?.Traits.HasFlag(FoodTraits.Milk) == true && s.Fixes.Lactose)];

    [Theory]
    [InlineData("mascarpone", "Pflanzlicher Frischkäse")]
    [InlineData("ricotta", "Pflanzlicher Frischkäse")]
    [InlineData("feta", "Pflanzlicher Feta (Block)")]
    [InlineData("schafskäse feta", "Pflanzlicher Feta (Block)")]
    [InlineData("sauerrahm", "Sojajoghurt (natur)")]
    [InlineData("saure sahne", "Sojajoghurt (natur)")]
    [InlineData("schmand", "Sojajoghurt (natur)")]
    public void RawTopping_GetsAPlantSwap(string ingredient, string expected) =>
        Assert.Contains(expected, MilkFree(ingredient, CookingContext.RawTopping).Select(s => s.ToDisplay));

    [Theory]
    [InlineData("mascarpone")]
    [InlineData("ricotta")]
    [InlineData("feta")]
    [InlineData("schmand")]
    public void PlantSwap_OnlyForTheRawTopping(string ingredient) =>
        Assert.Empty(MilkFree(ingredient, CookingContext.Baking));

    [Theory]
    [InlineData("mascarpone")]
    [InlineData("ricotta")]
    [InlineData("feta")]
    [InlineData("sauerrahm")]
    [InlineData("saure sahne")]
    [InlineData("schmand")]
    public void PlantSwap_NeverClaimsToFixHistamine(string ingredient) =>
        Assert.All(MilkFree(ingredient, CookingContext.RawTopping), s => Assert.False(s.Fixes!.Histamine));

    [Fact]
    public void PlantFeta_AlsoFixesAnimalRennet() =>
        Assert.True(MilkFree("feta", CookingContext.RawTopping).Single().Fixes!.Traits.HasFlag(FoodTraits.AnimalRennet));
}
