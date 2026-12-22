using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Mince, sausages and roasts of a plant or fungus protein are no meat, but meat next to one stays meat.</summary>
public class PlantMeatNameTests
{
    private const FoodTraits AnyMeat = FoodTraits.Meat | FoodTraits.MammalMeat | FoodTraits.Pork;
    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Tofu-Hack", FoodTraits.Soy)]
    [InlineData("Tofu Hackfleisch", FoodTraits.Soy)]
    [InlineData("Sojahackfleisch", FoodTraits.Soy)]
    [InlineData("Sojaprotein-Hack", FoodTraits.Soy)]
    [InlineData("Tofu-Hackbraten", FoodTraits.Soy)]
    [InlineData("Tofu-Würstchen", FoodTraits.Soy)]
    [InlineData("Tofu-Bratwürste", FoodTraits.Soy)]
    [InlineData("Tofu Grillwürstchen", FoodTraits.Soy)]
    [InlineData("Räuchertofu-Würstchen", FoodTraits.Soy)]
    [InlineData("Tofu-Frikadellen", FoodTraits.Soy)]
    [InlineData("Seitanwurst", FoodTraits.Gluten)]
    [InlineData("Seitanbraten", FoodTraits.Gluten)]
    [InlineData("Seitan-Döner", FoodTraits.Gluten)]
    [InlineData("Weizenprotein-Schnitzel", FoodTraits.Wheat)]
    [InlineData("Lupinenwürstchen", FoodTraits.Lupin)]
    [InlineData("Erbsenprotein-Hack", FoodTraits.Legumes)]
    [InlineData("Quorn Hack", FoodTraits.Egg)]
    [InlineData("Quorn-Würstchen", FoodTraits.Egg)]
    [InlineData("Quorn Chicken Nuggets", FoodTraits.Egg)]
    [InlineData("Quorn® Schnitzel", FoodTraits.Egg)]
    [InlineData("Quorn® Hack", FoodTraits.Egg)]
    [InlineData("Quorn-Hack-Pfanne", FoodTraits.Egg)]
    [InlineData("Tofu (Geschnetzeltes)", FoodTraits.Soy)]
    [InlineData("Seitan (Steaks)", FoodTraits.Gluten)]
    [InlineData("Tofu-Hack, gewürzt", FoodTraits.Soy)]
    [InlineData("Tofu-Hack mariniert", FoodTraits.Soy)]
    [InlineData("Tofu-Hack in Sauce", FoodTraits.Soy)]
    [InlineData("Tofu-Fleischstreifen", FoodTraits.Soy)]
    public void MeatWordAfterAPlantProtein_IsNoMeat_AndKeepsItsAllergens(string line, FoodTraits keeps)
    {
        foreach (var canonical in new[] { string.Empty, line })
        {
            var match = Traits.Match(canonical, line);
            Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & AnyMeat);
            Assert.True(match.Contains.HasFlag(keeps));
        }
    }

    [Theory]
    [InlineData("Planted Chicken")]
    [InlineData("planted.chicken")]
    [InlineData("planted.schnitzel")]
    [InlineData("Planted Pulled Pork")]
    [InlineData("Planted Chicken Curry")]
    [InlineData("planted Hähnchen")]
    [InlineData("Planted® Chicken")]
    public void MeatFreeBrand_IsNoMeat_AndLeavesItsProteinToTheLabel(string line)
    {
        var match = Traits.Match(line, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & AnyMeat);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Soy | FoodTraits.Wheat | FoodTraits.Gluten | FoodTraits.Legumes));
    }

    [Theory]
    [InlineData("Tofu, Hackfleisch")]
    [InlineData("Tofu + Hackfleisch")]
    [InlineData("Tofu/Hackfleisch")]
    [InlineData("Tofu und Hackfleisch")]
    [InlineData("Tofu mit Hackfleisch")]
    [InlineData("Tofu, Steak")]
    [InlineData("Seitan, Würstchen")]
    [InlineData("Tofu-Hackfleisch-Mischung")]
    [InlineData("Tofu-Hackfleisch-Pfanne")]
    [InlineData("Tofu-Hack und Hackfleisch")]
    [InlineData("Soja Putenhack")]
    [InlineData("Soja Rehhack")]
    [InlineData("Sojasauce Hackfleisch")]
    [InlineData("Sojasprossen Hackfleisch")]
    [InlineData("Hackfleisch (Tofu)")]
    [InlineData("Tofu-Speck-Spiesse")]
    [InlineData("Tofu-Hähnchen-Spiess")]
    [InlineData("Quorn, Chicken")]
    [InlineData("Quorn oder Hähnchen")]
    [InlineData("Quorn Hack und Speck")]
    [InlineData("Lachs-Würstchen")]
    [InlineData("Quorn-Hackfleisch-Mischung")]
    [InlineData("Quorn-Hähnchen-Mischung")]
    [InlineData("Planted-Hackfleisch-Mix")]
    [InlineData("Tofu-Hackfleisch-Suppe")]
    [InlineData("Tofu-Hackfleisch-Lasagne")]
    [InlineData("Tofu-Hackfleisch-Bolognese")]
    [InlineData("Tofu-Hackfleisch-Ragout")]
    [InlineData("Tofu-Hackfleisch-Masse")]
    [InlineData("Tofu-Hackfleisch-Teigtaschen")]
    [InlineData("Tofu Hackfleischsuppe")]
    [InlineData("Tofu Fleischsalat")]
    [InlineData("Tofu-Hackfleisch-Moussaka")]
    [InlineData("Tofu (Hackfleisch)")]
    [InlineData("Tofu Hackfleisch vom Rind")]
    [InlineData("Quorn Hack vom Rind")]
    public void MeatNextToAPlantProtein_StaysMeat(string line)
    {
        Assert.True(Traits.Match(line, line).Contains.HasFlag(FoodTraits.Meat));
        Assert.True(Traits.Match(string.Empty, line).Contains.HasFlag(FoodTraits.Meat));
    }

    [Fact]
    public void ProteinAtTheEndOfTheName_SaysNothingAboutTheLineAsWritten() =>
        Assert.True(Traits.Match("tofu", "Hackfleisch").Contains.HasFlag(FoodTraits.Meat));

    [Fact]
    public void FishBeforeACommaAndACut_IsStillTheFish() =>
        Assert.False(Traits.Match(string.Empty, "Thunfisch, Steak").Contains.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("Tofu-Würstchen", true)]
    [InlineData("vegane Tofu-Würstchen", false)]
    [InlineData("Tofu-Hack", false)]
    [InlineData("Tofu-Hackbällchen", true)]
    [InlineData("Tofu-Hackbraten", true)]
    [InlineData("Tofu-Fleischbällchen", true)]
    [InlineData("Soja-Hackfleisch-Bällchen", true)]
    [InlineData("Seitanbraten", false)]
    public void PlantSausage_MayBeBoundWithEgg_PlainMinceNot(string line, bool mayEgg) =>
        Assert.Equal(mayEgg, Traits.Match(line, line).MayContain.HasFlag(FoodTraits.Egg));

    [Theory]
    [InlineData("Tofu Hackfleisch vom Rind")]
    [InlineData("Tofu Hack (Rind)")]
    [InlineData("Soja Bratwurst vom Schwein")]
    [InlineData("Quorn Hack vom Rind")]
    public void MeatOfANamedAnimal_KeepsItsSwaps(string line)
    {
        var match = Traits.Match(line, line);
        Assert.Contains(match.HeadEntries, e => e.Contains.HasFlag(FoodTraits.Meat) && e.Alternatives.Count > 0);
    }

    [Theory]
    [InlineData("Sonnenblumenhack")]
    [InlineData("Sonnenblumen-Hack")]
    public void SunflowerMince_IsNoMeat(string line) =>
        Assert.Equal(FoodTraits.None, (Traits.Match(line, line).Contains | Traits.Match(line, line).MayContain) & AnyMeat);

    [Theory]
    [InlineData("Tofu-Hack")]
    [InlineData("Quorn Hackfleisch")]
    [InlineData("Seitan-Salami")]
    [InlineData("Quorn Speck")]
    [InlineData("Planted Chicken")]
    public void PlantProduct_GetsNoMeatAsASwap(string line) =>
        Assert.DoesNotContain(
            Enum.GetValues<CookingContext>().SelectMany(c => Kb.FindAll(line, line, c)).Where(s => !s.LabelCheck),
            s => Traits.Match(s.ToDisplay).Contains.HasFlag(FoodTraits.Meat));
}
