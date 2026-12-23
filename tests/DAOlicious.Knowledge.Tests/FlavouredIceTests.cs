using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Ice cream named after its flavour, and the names that only look like it.</summary>
public class FlavouredIceTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Erdbeereis")]
    [InlineData("Himbeer-Eis")]
    [InlineData("Zitronen Eis")]
    [InlineData("Mangoeis")]
    [InlineData("Früchteeis")]
    [InlineData("Waldfruchteis")]
    [InlineData("Karamelleis")]
    [InlineData("Zimt-Eis")]
    [InlineData("Erdbeereiskugeln")]
    [InlineData("Speiseeis")]
    [InlineData("Erdbeereis oder Sorbet")]
    public void IceOfAFlavour_MayHoldMilkEggAndLactose(string line)
    {
        var match = Matcher.Match(line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Milk));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Milk | FoodTraits.Egg));
        Assert.Equal(LactoseLoad.High, match.Lactose);
    }

    [Theory]
    [InlineData("Stracciatella")]
    [InlineData("Stracciatella-Eis")]
    [InlineData("Stracciatellaeis")]
    [InlineData("Spaghettieis")]
    [InlineData("Spaghetti-Eis")]
    public void MilkIce_HoldsMilkAndNoPasta(string line)
    {
        var match = Matcher.Match(line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Milk));
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Gluten));
        Assert.Equal(LactoseLoad.High, match.Lactose);
    }

    [Theory]
    [InlineData("Zitronensorbet")]
    [InlineData("Wassereis")]
    [InlineData("Fruchteiswürfel")]
    [InlineData("Zitronen-Eiswürfel")]
    [InlineData("Früchteeistee")]
    [InlineData("Fruchteis (Sorbet)")]
    [InlineData("Fruchteis (Wassereis)")]
    [InlineData("Erdbeereis-Sorbet")]
    [InlineData("Zitronen-Eis (Sorbet)")]
    [InlineData("Speiseeis (Sorbet)")]
    [InlineData("200 g Eis (Sorbet)")]
    [InlineData("gemischtes Fruchteis (Sorbet)")]
    [InlineData("4 Kugeln selbstgemachtes Walderdbeereis (Sorbet)")]
    [InlineData("Fruchteis-Würfel")]
    [InlineData("Fruchteis (Würfel)")]
    [InlineData("Fruchteis Wuerfel")]
    [InlineData("Fruchteis Tee")]
    [InlineData("Sorbet (Erdbeereis)")]
    [InlineData("Mangoreis")]
    [InlineData("Kirschreis")]
    [InlineData("Himbeeressig")]
    [InlineData("veganes Erdbeereis")]
    public void NoMilkIce_StaysFreeOfMilk(string line)
    {
        var match = Matcher.Match(line);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Milk));
        Assert.NotEqual(LactoseLoad.High, match.Lactose);
    }

    [Theory]
    [InlineData("Zitronen-Eis-Würfel")]
    [InlineData("Mango Eis-Würfel")]
    [InlineData("Kaffee-Eis-Wuerfel")]
    [InlineData("Zitronen-Eis-Tee")]
    [InlineData("Zitronen-Eis Würfel")]
    [InlineData("Mango Eis (Würfel)")]
    [InlineData("Zitroneneis Tee")]
    public void HyphenatedIceCubesAndIcedTea_NameNoLactose(string line) => Assert.Null(Matcher.Match(line).Lactose);

    [Theory]
    [InlineData("Spaghetti, Eis")]
    [InlineData("Minze Eis")]
    [InlineData("Erdbeeren, Eis")]
    public void FoodNextToIce_StaysTwoFoods(string line) => Assert.NotEqual(LactoseLoad.High, Matcher.Match(line).Lactose);

    [Theory]
    [InlineData("laktosefreies Erdbeereis")]
    [InlineData("Zitroneneis (laktosefrei)")]
    public void LactoseFreeIce_HasNoLactose(string line) => Assert.Equal(LactoseLoad.None, Matcher.Match(line).Lactose);

    [Theory]
    [InlineData("Vanilleeis (Sorbet)")]
    [InlineData("Vanille-Eis (Sorbet)")]
    [InlineData("Vanille Eis (Sorbet)")]
    [InlineData("Vanilleeis-Sorbet")]
    [InlineData("Vanille-Eis-Sorbet")]
    [InlineData("Haselnuss-Eis (Sorbet)")]
    [InlineData("Milch-Eis (Sorbet)")]
    [InlineData("Vanille-Speiseeis (Sorbet)")]
    [InlineData("Vanille-Erdbeer-Eis (Sorbet)")]
    [InlineData("Vanille Erdbeer Eis (Sorbet)")]
    [InlineData("Vanille Erdbeer-Eis (Sorbet)")]
    [InlineData("Vanille Erdbeer-Eis-Sorbet")]
    [InlineData("Vanille Himbeer Eis (Wassereis)")]
    [InlineData("Vanille-Kirsch-Eis (Sorbet)")]
    [InlineData("Haselnuss Mango Eis (Sorbet)")]
    [InlineData("Walnuss Mango Eis (Sorbet)")]
    [InlineData("Kokos Mango Eis (Sorbet)")]
    [InlineData("Schoko Kirsch Eis (Sorbet)")]
    [InlineData("Schoko Bananen Eis (Sorbet)")]
    [InlineData("Schokokirscheis (Sorbet)")]
    [InlineData("Milch Mango Eis (Sorbet)")]
    [InlineData("200 g Vanille Erdbeer Eis (Sorbet)")]
    public void SorbetBehindAMilkIce_KeepsMilkAndEgg(string line)
    {
        var match = Matcher.Match(line);
        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.Milk | FoodTraits.Egg));
    }

    [Theory]
    [InlineData("Fruchteistee")]
    [InlineData("Fruchteis-Tee")]
    [InlineData("Früchteeistee")]
    [InlineData("Zitroneneistee")]
    public void IcedTea_MayHoldSalicylatesLikeTea(string line) =>
        Assert.True((Matcher.Match(line).Contains | Matcher.Match(line).MayContain).HasFlag(FoodTraits.Salicylates));

    [Theory]
    [InlineData("erdbeereis")]
    [InlineData("himbeereis")]
    [InlineData("ingwereis")]
    [InlineData("wassereis")]
    public void IceThatEndsInReis_IsNotRatedAsRice(string name) =>
        Assert.Equal(Knowledge.GapOf("mangoeis", string.Empty) is KnowledgeGap.Histamine or KnowledgeGap.Unknown,
            Knowledge.GapOf(name, string.Empty) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);

    [Fact]
    public void FruitOfTheIce_StillCounts() =>
        Assert.True(Matcher.Match("Erdbeereis").Contains.HasFlag(FoodTraits.Salicylates));

    [Fact]
    public void FruitOfTheSorbet_StillCounts() =>
        Assert.True(Matcher.Match("Erdbeereis (Sorbet)").Contains.HasFlag(FoodTraits.Salicylates));

    [Fact]
    public void BareStracciatella_MayHoldTheChocolate()
    {
        var match = Matcher.Match("Stracciatella");
        Assert.False(match.Contains.HasFlag(FoodTraits.Nickel));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Nickel));
    }
}
