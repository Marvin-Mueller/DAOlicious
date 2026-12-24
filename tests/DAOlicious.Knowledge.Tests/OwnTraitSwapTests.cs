using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A swap from traits.json replaces one food of a line, so it settles only what no other food of the
/// line brings: coconut aminos for the soy sauce leave the tofu on the plate.
/// </summary>
public class OwnTraitSwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("sojasauce mit tofu", "2 EL Sojasauce mit Tofu", FoodTraits.Soy)]
    [InlineData("tofu und sojasauce", "Tofu und Sojasauce", FoodTraits.Soy)]
    [InlineData("hummus und tahini", "Hummus und Tahini", FoodTraits.Sesame)]
    [InlineData("butter und quark", "Butter und Quark", FoodTraits.Milk)]
    [InlineData("milch und buttermilch", "Milch und Buttermilch", FoodTraits.Milk)]
    [InlineData("butter mit parmesan", "100 g Butter mit Parmesan", FoodTraits.Milk)]
    [InlineData("butter ohne salz mit joghurt", "Butter ohne Salz plus 100 g Joghurt", FoodTraits.Milk)]
    [InlineData("rinderbrühe und rindfleisch", "Rinderbrühe und Rindfleisch", FoodTraits.Meat)]
    [InlineData("käse und gouda", "Käse und Gouda", FoodTraits.AnimalRennet)]
    // Bread may hold milk, which its label says and no plant butter changes.
    [InlineData("brot mit butter", "2 Scheiben Brot mit Butter", FoodTraits.Milk)]
    [InlineData("soba mit sojasauce", "200 g Soba mit Sojasauce", FoodTraits.Gluten)]
    [InlineData("sojasauce und soba", "Sojasauce und Soba", FoodTraits.Gluten)]
    [InlineData("brot ohne hefe mit gerste", "Brot ohne Hefe plus 100 g Gerste", FoodTraits.Gluten)]
    public void ASwapForOneFood_LeavesTheOther(string canonical, string raw, FoodTraits avoided) =>
        Assert.Null(ChosenFor(canonical, raw, avoided));

    [Theory]
    [InlineData("sojasauce mit tofu", "2 EL Sojasauce mit Tofu", FoodTraits.Gluten)]
    [InlineData("soba mit sojasauce", "200 g Soba mit Sojasauce", FoodTraits.Soy)]
    [InlineData("nudeln mit butter", "200 g Nudeln mit Butter", FoodTraits.Milk)]
    [InlineData("kartoffeln und butter", "Kartoffeln und Butter", FoodTraits.Milk)]
    public void ASwap_SettlesWhatOnlyItsFoodBrings(string canonical, string raw, FoodTraits avoided) =>
        Assert.NotNull(ChosenFor(canonical, raw, avoided));

    [Theory]
    [InlineData("käse und gouda", "200 g Käse, Gouda", FoodTraits.AnimalRennet)]
    [InlineData("nuss und walnuss", "100 g Nüsse, Walnüsse", FoodTraits.Walnut)]
    [InlineData("wurst und salami", "200 g Wurst, Salami", FoodTraits.Meat)]
    [InlineData("wein und weißwein", "250 ml Wein, Weißwein", FoodTraits.Alcohol)]
    [InlineData("blätterteig mit butter", "1 Rolle Blätterteig mit Butter", FoodTraits.Milk)]
    [InlineData("milch und für den milchreis", "250 ml Milch, für den Milchreis", FoodTraits.Milk)]
    [InlineData("mehl für den hefeteig mit milch", "Mehl für den Hefeteig mit Milch", FoodTraits.Milk)]
    [InlineData("parmesansauce und joghurt-sauce", "Parmesan- und Joghurt-Sauce", FoodTraits.AnimalRennet)]
    [InlineData("butter und butter", "Butter und Butter", FoodTraits.Milk)]
    [InlineData("sojasauce mit weizen", "2 EL Sojasauce mit Weizen", FoodTraits.Gluten)]
    [InlineData("brot mit gerste", "Brot mit Gerste", FoodTraits.Gluten)]
    [InlineData("brot mit salz und gerste", "Brot mit Salz und Gerste", FoodTraits.Gluten)]
    public void OneFoodNamedTwice_KeepsItsSwap(string canonical, string raw, FoodTraits avoided) =>
        Assert.NotNull(ChosenFor(canonical, raw, avoided));

    /// <summary>The swap for the person; "check the label" is none.</summary>
    private static Substitution? ChosenFor(string canonical, string raw, FoodTraits avoided)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoided };
        var line = new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.Any);
        var flag = new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single();
        return VerdictRule.ChooseSubstitution(flag, [settings]) is { LabelCheck: false } swap ? swap : null;
    }
}
