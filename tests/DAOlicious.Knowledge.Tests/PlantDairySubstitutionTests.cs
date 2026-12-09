using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Yoghurt, kefir, quark, cream cheese, butter and melting cheese get a plant swap for a milk
/// allergy or a vegan person. The swap fixes Milk and Lactose only, never Histamine, and brings
/// its own base (soy, nuts, oats) along through the lookup.
/// </summary>
public class PlantDairySubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();

    private static List<Substitution> MilkFree(string ingredient, CookingContext context) =>
        [.. Kb.FindAll(ingredient, ingredient, context)
            .Where(s => s.Fixes?.Traits.HasFlag(FoodTraits.Milk) == true && s.Fixes.Lactose)];

    [Theory]
    [InlineData("joghurt", CookingContext.Any, "Sojajoghurt (natur)")]
    [InlineData("naturjoghurt", CookingContext.Sauce, "Sojajoghurt (natur)")]
    [InlineData("kefir", CookingContext.Any, "Sojajoghurt, mit Sojadrink verdünnt")]
    [InlineData("quark", CookingContext.Baking, "Pflanzliche Quark-Alternative")]
    [InlineData("magerquark", CookingContext.Any, "Pflanzliche Quark-Alternative")]
    [InlineData("frischkäse", CookingContext.Any, "Pflanzlicher Frischkäse")]
    [InlineData("butter", CookingContext.Any, "Pflanzenbutter (Block)")]
    [InlineData("butter", CookingContext.Sauce, "Pflanzenbutter (Block)")]
    [InlineData("geriebener käse", CookingContext.Baking, "Pflanzlicher Reibkäse")]
    [InlineData("gouda", CookingContext.Baking, "Pflanzlicher Reibkäse")]
    [InlineData("emmentaler", CookingContext.Baking, "Pflanzlicher Reibkäse")]
    [InlineData("gruyère", CookingContext.Baking, "Pflanzlicher Reibkäse")]
    [InlineData("mozzarella", CookingContext.Baking, "Pflanzlicher Reibkäse")]
    public void Dairy_GetsAPlantSwap(string ingredient, CookingContext context, string expected) =>
        Assert.Contains(expected, MilkFree(ingredient, context).Select(s => s.ToDisplay));

    [Theory]
    [InlineData("gouda", CookingContext.RawTopping)]
    [InlineData("käse", CookingContext.Any)]
    public void Cheese_GetsThePlantGratedCheese_OnlyInTheOven(string ingredient, CookingContext context) =>
        Assert.DoesNotContain("Pflanzlicher Reibkäse", MilkFree(ingredient, context).Select(s => s.ToDisplay));

    [Theory]
    [InlineData("joghurt")]
    [InlineData("kefir")]
    [InlineData("quark")]
    [InlineData("frischkäse")]
    [InlineData("butter")]
    public void PlantSwap_NeverClaimsToFixHistamine(string ingredient) =>
        Assert.All(MilkFree(ingredient, CookingContext.Any), s => Assert.False(s.Fixes!.Histamine));

    [Theory]
    [InlineData("Sojajoghurt (natur)", FoodTraits.Soy)]
    [InlineData("Pflanzenquark", FoodTraits.None)]
    [InlineData("Pflanzenfrischkäse", FoodTraits.None)]
    [InlineData("Pflanzenkäse", FoodTraits.None)]
    [InlineData("Pflanzenbutter", FoodTraits.None)]
    public void PlantSwap_HasNoMilk_AndBringsItsBase(string substitute, FoodTraits contains)
    {
        var match = Traits.Match(substitute);
        Assert.False(match.Contains.HasFlag(FoodTraits.Milk));
        Assert.False(match.MayContain.HasFlag(FoodTraits.Milk));
        Assert.True(match.Contains.HasFlag(contains));
    }

    [Theory]
    [InlineData("Pflanzenfrischkäse", FoodTraits.TreeNuts)]
    [InlineData("Pflanzenkäse", FoodTraits.TreeNuts)]
    [InlineData("Pflanzenquark", FoodTraits.Soy)]
    [InlineData("Pflanzenbutter", FoodTraits.Soy)]
    public void PlantBase_DependsOnTheProduct(string substitute, FoodTraits may) =>
        Assert.True(Traits.Match(substitute).MayContain.HasFlag(may));
}
