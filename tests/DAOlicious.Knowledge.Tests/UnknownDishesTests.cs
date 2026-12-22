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

    /// <summary>A title with one species settles the cutlet, never the ham in it.</summary>
    [Theory]
    [InlineData("Poulet Cordon bleu mit Pommes")]
    [InlineData("Kalbs-Cordon-bleu")]
    public void CordonBleu_UnderATitleWithASpecies_MayStillHoldPork(string title)
    {
        var profile = Kb.ForTitle(title)!.LookupProfile("cordon bleu", "2 Cordon bleu")!;
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Pork));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.MammalMeat));
    }

    /// <summary>Saltimbocca holds raw ham, but the dish is veal: its cutlets must not turn into pork.</summary>
    [Fact]
    public void Saltimbocca_InATitle_IsNoPorkDish()
    {
        Assert.Null(Traits.SpeciesOfTitle("Saltimbocca"));
        Assert.Null(Traits.SpeciesOfRecipe("Abendessen", ["Saltimbocca"]));
        Assert.Equal(FoodTraits.MammalMeat, Traits.SpeciesOfTitle("Kalbs-Saltimbocca"));
    }

    /// <summary>In a title the liver is a garnish: it must not turn the fillet of the recipe into poultry.</summary>
    [Fact]
    public void FoieGras_InATitle_SettlesNoOtherMeat() =>
        Assert.Null(Traits.SpeciesOfTitle("Filet mit Foie gras"));

    /// <summary>A gluten-free bake may hold gluten-free wheat starch (sources.md LAEKH).</summary>
    [Theory]
    [InlineData("glutenfreie bagels")]
    [InlineData("glutenfreie donuts")]
    [InlineData("glutenfreie salzstangen")]
    [InlineData("glutenfreier gyozateig")]
    [InlineData("glutenfreier gyoza-teig")]
    [InlineData("glutenfreie gyozablätter")]
    [InlineData("glutenfreie gyoza-blätter")]
    [InlineData("glutenfreier frühlingsrollenteig")]
    [InlineData("glutenfreier frühlingsrollen-teig")]
    [InlineData("glutenfreie frühlingsrollenblätter")]
    [InlineData("glutenfreie frühlingsrollen-blätter")]
    public void GlutenFreeBake_MayStillContainWheat(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;
        Assert.False(profile.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Wheat));
    }

    private static readonly string[] Vanilla = ["vanille", "vanille-"];
    private static readonly string[] Sauce = ["sauce", "saucen", "soße", "soßen"];
    private static readonly string[] Powder = ["pulver", "-pulver"];

    /// <summary>All spellings of the powder are starch and flavour, not the milky sauce.</summary>
    [Fact]
    public void VanillaSaucePowder_InAnySpelling_HoldsNoMilkForCertain()
    {
        var spellings = from vanilla in Vanilla
                        from sauce in Sauce
                        from powder in Powder
                        select vanilla + sauce + powder;
        Assert.All(spellings, name =>
        {
            var profile = Kb.LookupProfile(name, name)!;
            Assert.Equal(FoodTraits.None, profile.Contains);
            Assert.Equal(FoodTraits.Milk, profile.MayContain);
        });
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

    /// <summary>A dish listed with its sauce is still the dish; only one name of both is the sauce.</summary>
    [Theory]
    [InlineData("Pulled-Pork-Sauce", false)]
    [InlineData("Pulled Pork Sauce", false)]
    [InlineData("Pulled  Pork  Sauce", false)]
    [InlineData("Pulled Pork + Sauce", true)]
    [InlineData("Pulled Pork & Sauce", true)]
    [InlineData("Pulled Pork, Sauce", true)]
    [InlineData("Pulled Pork (Sauce)", true)]
    [InlineData("Pulled Pork - Sauce", true)]
    [InlineData("Pulled Pork – Sauce", true)]
    [InlineData("Pulled Pork / Sauce", true)]
    [InlineData("Pulled Pork 100 ml Sauce", true)]
    [InlineData("Pulled Pork, Jackfruit", true)]
    [InlineData("Pulled Pork Jackfruit", false)]
    public void DishWithItsSauce_KeepsTheMeatOfTheDish(string line, bool meat)
    {
        Assert.Equal(meat, Traits.Match(line).Contains.HasFlag(FoodTraits.Meat));
        Assert.Equal(meat, Traits.Match("Beilage", line).Contains.HasFlag(FoodTraits.Meat));
    }

    /// <summary>"gewürzt" folds to a word that starts like the spice.</summary>
    [Fact]
    public void SeasonedMeat_IsNoSpiceMix() =>
        Assert.All(["Spareribs gewürzt", "Spare Ribs gewürzt", "Pulled Pork gewürzt"],
            line => Assert.True(Traits.Match(line).Contains.HasFlag(FoodTraits.Meat)));
}
