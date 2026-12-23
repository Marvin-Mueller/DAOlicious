using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Vegan" takes the milk and the meat away, but a substitute is made of something: when its name
/// does not say of what, soy, gluten and nuts depend on the product (sources.md PLS).
/// </summary>
public class PlantSubstituteTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("veganer Rahm")]
    [InlineData("pflanzliche Sahne")]
    [InlineData("veganes Joghurt")]
    [InlineData("Joghurt (vegan)")]
    [InlineData("veganer Mozzarella")]
    [InlineData("veganer Jogurt-Ersatz")]
    [InlineData("vegane Butter")]
    [InlineData("veganer Pudding")]
    public void DairySubstitute_DependsOnTheProduct(string line)
    {
        var match = Matcher.Match(line);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Milk));
        Assert.True(match.MayContain.HasFlag(
            FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.TreeNuts | FoodTraits.Almond | FoodTraits.Cashew));
    }

    [Theory]
    [InlineData("veganes Poulet", false)]
    [InlineData("pflanzlicher Lachs", false)]
    [InlineData("vegane Garnelen", false)]
    [InlineData("vegane St. Galler Bratwurst", false)]
    [InlineData("vegetarische Wurst", true)]
    [InlineData("vegetarisches Hackfleisch", true)]
    [InlineData("vegetarisches Hack", true)]
    [InlineData("vegetarischer Hackbraten", true)]
    [InlineData("Veggiehack", true)]
    [InlineData("Veggiewürstchen", true)]
    [InlineData("Pflanzenkäse, vegetarische Wurst", true)]
    [InlineData("Veggie-Schnitzel", true)]
    public void MeatSubstitute_DependsOnTheProduct_WithEggAndMilkOnlyWhenVegetarian(string line, bool eggAndMilk)
    {
        var may = Matcher.Match(line).MayContain;
        Assert.True(may.HasFlag(FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.Equal(eggAndMilk, may.HasFlag(FoodTraits.Egg | FoodTraits.Milk));
        Assert.Equal(eggAndMilk, (may & (FoodTraits.Egg | FoodTraits.Milk)) != FoodTraits.None);
    }

    /// <summary>Pea protein and lupin are as common a base as they are easy to overlook.</summary>
    [Theory]
    [InlineData("veganes Poulet")]
    [InlineData("veganes Hack")]
    [InlineData("vegetarische Hackfleischalternative")]
    [InlineData("Fleischersatz")]
    [InlineData("Veggiewurst")]
    [InlineData("vegane Garnelen")]
    public void MeatSubstitute_MayHoldPeaProteinAndLupin(string line) =>
        Assert.True(Matcher.Match(line).MayContain.HasFlag(FoodTraits.Lupin | FoodTraits.Legumes | FoodTraits.Gos));

    [Theory]
    [InlineData("vegane Bratwurst aus Soja")]
    [InlineData("vegetarische Soja-Würstchen")]
    [InlineData("vegane Gelatine")]
    [InlineData("veganer Rahm")]
    public void NamedPlantOrOtherSubstitute_GetsNoPeaOrLupin(string line) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(line).MayContain & (FoodTraits.Lupin | FoodTraits.Legumes));

    /// <summary>The butter of a bake is up to the recipe, so its vegan form may hold soy margarine or a soy drink; the flour settles nothing.</summary>
    [Theory]
    [InlineData("veganer Blätterteig")]
    [InlineData("Kuchenteig (vegan)")]
    [InlineData("vegane Tarte")]
    [InlineData("vegane Nussschnecke")]
    [InlineData("veganer Mürbeteig aus Dinkel")]
    [InlineData("vegane Zimtschnecken")]
    [InlineData("veganer Kuchen")]
    public void VeganBake_MayHoldSoy(string line)
    {
        var match = Matcher.Match(line);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Soy));
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Milk));
    }

    [Theory]
    [InlineData("Blätterteig")]
    [InlineData("vegane Salzstangen")]
    [InlineData("vegane Spaghetti")]
    [InlineData("veganer Blätterteig ohne Soja")]
    [InlineData("vegane Tarte, sojafrei")]
    public void OtherOrSoyFreeBake_GetsNoSoy(string line) =>
        Assert.False(Matcher.Match(line).MayContain.HasFlag(FoodTraits.Soy));

    [Fact]
    public void PlainMargarine_MayHoldMilkOrSoy()
    {
        Assert.Equal(FoodTraits.Milk | FoodTraits.Soy, Matcher.Match("Margarine").MayContain);
        Assert.Equal(FoodTraits.Milk, Matcher.Match("Margarine ohne Soja").MayContain);
    }

    [Theory]
    [InlineData("vegane Margarine")]
    [InlineData("vegane Mayonnaise")]
    [InlineData("vegane Butterkekse")]
    [InlineData("vegane Mailänderli")]
    public void MargarineAndEggSubstitute_MayHoldSoyButNoNuts(string line)
    {
        var may = Matcher.Match(line).MayContain;
        Assert.True(may.HasFlag(FoodTraits.Soy));
        Assert.False(may.HasFlag(FoodTraits.TreeNuts));
    }

    [Theory]
    [InlineData("veganer Soja-Joghurt", FoodTraits.Soy)]
    [InlineData("veganer Joghurt aus Soja", FoodTraits.Soy)]
    [InlineData("vegane Cashew-Crème-fraîche", FoodTraits.Cashew)]
    [InlineData("veganer Joghurt auf Haferbasis", FoodTraits.Gluten)]
    [InlineData("veganer Joghurt auf Basis von Hafer", FoodTraits.Gluten)]
    public void NamedPlant_StaysAsItIs(string line, FoodTraits plant)
    {
        var match = Matcher.Match(line);
        Assert.True(match.Contains.HasFlag(plant));
        Assert.Equal(FoodTraits.None, match.MayContain & (FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.TreeNuts));
    }

    /// <summary>"Vegetarian" replaces only the meat of a sausage that also holds milk.</summary>
    [Fact]
    public void VegetarianSausageMadeWithMilk_TakesTheMeatRule()
    {
        var match = Matcher.Match("vegetarische St. Galler Bratwurst");
        Assert.True(match.Contains.HasFlag(FoodTraits.Milk));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Egg));
    }

    /// <summary>The plant says nothing about the binder: soy sausages are made with egg or wheat protein too.</summary>
    [Theory]
    [InlineData("vegetarische Soja-Würstchen", true)]
    [InlineData("vegetarische Sojawurst", true)]
    [InlineData("Sojawürstchen", true)]
    [InlineData("vegetarische Sojawürstchen", true)]
    [InlineData("vegane Sojawürstchen", false)]
    [InlineData("Tofuwürstchen", true)]
    [InlineData("vegetarisches Tofuschnitzel", true)]
    [InlineData("vegetarisches Soja-Schnitzel", true)]
    [InlineData("vegetarische Bratwurst aus Soja", true)]
    [InlineData("vegane Bratwurst aus Soja", false)]
    public void NamedPlantInMeatSubstitute_LeavesTheBinderOpen(string line, bool eggAndMilk)
    {
        var match = Matcher.Match(line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Soy));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.Equal(eggAndMilk ? FoodTraits.Egg | FoodTraits.Milk : FoodTraits.None, match.MayContain & (FoodTraits.Egg | FoodTraits.Milk));
    }

    /// <summary>In front of these foods the plant is the flavour or the flour, so the base stays open.</summary>
    [Theory]
    [InlineData("veganer Haselnuss-Joghurt")]
    [InlineData("veganes Haselnuss-Eis")]
    [InlineData("veganes Mandel-Eis")]
    [InlineData("veganes Mandeleis")]
    [InlineData("vegane Mandel-Glace")]
    [InlineData("vegane Mandelglace")]
    [InlineData("veganes Mandel-Vanilleeis")]
    [InlineData("veganer Kokos-Joghurt")]
    [InlineData("vegane Pfannkuchen")]
    [InlineData("vegane Dinkel-Pfannkuchen")]
    public void FlavourOrFlour_DoesNotNameTheBase(string line) =>
        Assert.True(Matcher.Match(line).MayContain.HasFlag(FoodTraits.Soy));

    /// <summary>A plant elsewhere on the line is an ingredient of its own and does not say what the substitute is made of.</summary>
    [Theory]
    [InlineData("veganer Joghurt mit Mandeln")]
    [InlineData("Mandeln, Joghurt (vegan)")]
    [InlineData("Reis und Joghurt, vegan")]
    public void PlantBesideTheSubstitute_DoesNotNameIt(string line) =>
        Assert.True(Matcher.Match(line).MayContain.HasFlag(FoodTraits.Soy | FoodTraits.Gluten));

    /// <summary>Every food on the line speaks for itself, also when another one names its plant or is curated.</summary>
    [Theory]
    [InlineData("veganer Joghurt oder Soja-Joghurt", "")]
    [InlineData("veganer joghurt", "veganer Joghurt oder Soja-Joghurt")]
    [InlineData("veganer Joghurt oder Joghurt aus Soja", "")]
    [InlineData("veganer Käse und Cashew-Käse", "")]
    [InlineData("Pflanzenkäse, veganer Joghurt", "")]
    [InlineData("pflanzenkäse", "Pflanzenkäse, veganer Joghurt")]
    public void NamedPlantOfAnotherFood_DoesNotSettleThisOne(string canonical, string line) =>
        Assert.True(Matcher.Match(canonical, line).MayContain.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));

    /// <summary>The canonical name and the written line are the same food, so one of them is enough.</summary>
    [Theory]
    [InlineData("joghurt", "veganer Joghurt aus Soja")]
    [InlineData("soja-joghurt", "veganer Joghurt (Soja)")]
    public void PlantNamedInOneOfTheTwoTexts_SettlesBoth(string canonical, string line) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(canonical, line).MayContain & (FoodTraits.Gluten | FoodTraits.TreeNuts));

    /// <summary>The compound swallows the nut, so its entry has to name both the milk and the nut.</summary>
    [Theory]
    [InlineData("Mandeleis", FoodTraits.Milk | FoodTraits.Almond)]
    [InlineData("Haselnusseis", FoodTraits.Milk | FoodTraits.Hazelnut)]
    [InlineData("Walnusseis", FoodTraits.Milk | FoodTraits.Walnut)]
    [InlineData("Pistazieneis", FoodTraits.Milk | FoodTraits.Pistachio)]
    [InlineData("Nusseis", FoodTraits.Milk | FoodTraits.TreeNuts)]
    [InlineData("Kokoseis", FoodTraits.Milk)]
    public void NutIceCream_HoldsMilkAndTheNut(string line, FoodTraits expected) =>
        Assert.True(Matcher.Match(line).Contains.HasFlag(expected));

    [Theory]
    [InlineData("Sahne")]
    [InlineData("laktosefreie Sahne")]
    [InlineData("Poulet")]
    [InlineData("vegetarischer Gouda")]
    [InlineData("vegane Gelatine")]
    [InlineData("pflanzliches Fett")]
    [InlineData("vegane rote Lebensmittelfarbe")]
    [InlineData("Hackfleisch (oder vegane Alternative)")]
    public void WithoutASubstitute_NothingIsAdded(string line) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(line).MayContain & (FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.TreeNuts));

    [Fact]
    public void FreeFrom_TakesTheAllergenOut()
    {
        Assert.False(Matcher.Match("vegane Sahne, sojafrei").MayContain.HasFlag(FoodTraits.Soy));
        Assert.False(Matcher.Match("vegane Sahne ohne Nüsse").MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.Equal(FoodTraits.None, Matcher.Match("vegane Sahne ohne Gluten").MayContain & (FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.Equal(FoodTraits.None, Matcher.Match("glutenfreier veganer Käse").MayContain & (FoodTraits.Gluten | FoodTraits.Wheat));
    }

    /// <summary>A curated plant product keeps its own reviewed list, so its swaps keep working.</summary>
    [Fact]
    public void CuratedPlantProduct_KeepsItsOwnList() =>
        Assert.False(Matcher.Match("pflanzenkäse", "Pflanzlicher Reibkäse").MayContain.HasFlag(FoodTraits.Gluten));
}
