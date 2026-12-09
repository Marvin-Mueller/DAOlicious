using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Cream gets a plant-based substitute wherever plant cooking creams work: in sauces and in the
/// oven (gratin, casserole). Whipped or raw cream gets none of them, they do not whip: it gets a
/// whippable plant cream instead, and whipping cream gets one in every context (#401).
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

    [Theory]
    [InlineData("sahne", CookingContext.RawTopping)]
    [InlineData("rahm", CookingContext.RawTopping)]
    [InlineData("schlagsahne", CookingContext.Any)]
    [InlineData("schlagsahne", CookingContext.RawTopping)]
    [InlineData("schlagrahm", CookingContext.Any)]
    public void WhippedCream_GetsAWhippablePlantCream(string ingredient, CookingContext context)
    {
        var plant = PlantSubstitutes(ingredient, context).ToList();
        Assert.Contains("Soja-Schlagcreme", plant);
        Assert.Contains("Hafer-Schlagcreme", plant);
    }

    [Fact]
    public void WhippingCream_InASauce_PrefersTheCookingCream() =>
        Assert.Equal("Hafer-Kochcreme", PlantSubstitutes("schlagsahne", CookingContext.Sauce).First());

    [Theory]
    [InlineData("sahne", CookingContext.Sauce)]
    [InlineData("sahne", CookingContext.Any)]
    [InlineData("saure sahne", CookingContext.RawTopping)]
    [InlineData("sauerrahm", CookingContext.RawTopping)]
    public void CreamThatIsNotWhipped_GetsNoWhippingCream(string ingredient, CookingContext context) =>
        Assert.DoesNotContain(PlantSubstitutes(ingredient, context), s => s.EndsWith("Schlagcreme", StringComparison.Ordinal));

    [Fact]
    public void SourCream_KeepsTheCookingCreamInSauces() =>
        Assert.Contains("Hafer-Kochcreme", PlantSubstitutes("saure sahne", CookingContext.Sauce));

    [Theory]
    [InlineData("Soja-Schlagcreme", FoodTraits.Soy)]
    [InlineData("Hafer-Schlagcreme", FoodTraits.Gluten)]
    public void WhippablePlantCream_BringsItsOwnAllergen(string substitute, FoodTraits trait) =>
        Assert.True(TraitMatcher.LoadEmbedded().Match(substitute).Contains.HasFlag(trait));
}
