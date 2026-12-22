using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Dishes and foods whose name hides the allergen (unknown-dishes-allergens, sources.md UDA). The
/// names themselves are in the golden set; here is what a golden line cannot show.
/// </summary>
public class UnknownDishesTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("quiche")]
    [InlineData("tarte")]
    [InlineData("strudel")]
    [InlineData("wähe")]
    [InlineData("cordon bleu")]
    [InlineData("foie gras")]
    [InlineData("reblochon")]
    [InlineData("tiramisu")]
    public void Dish_IsNoLongerUnknown(string name) =>
        Assert.NotEqual(KnowledgeGap.Unknown, Kb.GapOf(name, name));

    /// <summary>The ham in it may be pork whatever the cutlet is.</summary>
    [Theory]
    [InlineData("poulet-cordon-bleu")]
    [InlineData("kalbs-cordon-bleu")]
    public void CordonBleu_OfANamedSpecies_MayStillHoldPork(string name) =>
        Assert.True(Kb.LookupProfile(name, name)!.MayContain.HasFlag(FoodTraits.Pork));

    /// <summary>In a title the liver is a garnish: it must not turn the fillet of the recipe into poultry.</summary>
    [Fact]
    public void FoieGras_InATitle_SettlesNoOtherMeat() =>
        Assert.Null(Traits.SpeciesOfTitle("Filet mit Foie gras"));

    /// <summary>A gluten-free bake may hold gluten-free wheat starch (sources.md LAEKH).</summary>
    [Theory]
    [InlineData("glutenfreie bagels")]
    [InlineData("glutenfreie donuts")]
    [InlineData("glutenfreie salzstangen")]
    public void GlutenFreeBake_MayStillContainWheat(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;
        Assert.False(profile.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Wheat));
    }

    [Theory]
    [InlineData("frische berliner", true)]
    [InlineData("berliner weisse", false)]
    [InlineData("berliner luft", false)]
    public void Berliner_IsADoughnutOnlyAsTheNameItself(string name, bool doughnut) =>
        Assert.Equal(doughnut, (Kb.LookupProfile(name, name)?.Contains ?? FoodTraits.None).HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("clotted cream", FoodTraits.Milk)]
    [InlineData("blanc battu", FoodTraits.Milk)]
    [InlineData("bagel", FoodTraits.Gluten)]
    [InlineData("maispoularde", FoodTraits.Meat)]
    public void Variant_TakesTheSwapsOfItsMainFood(string name, FoodTraits solved) =>
        Assert.Contains(Enum.GetValues<CookingContext>().SelectMany(c => Kb.FindAll(name, name, c)),
            s => s.Fixes?.Traits.HasFlag(solved) == true);
}
