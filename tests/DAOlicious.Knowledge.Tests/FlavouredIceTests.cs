using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Ice cream named after its flavour, and the names that only look like it.</summary>
public class FlavouredIceTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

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
    [InlineData("Spaghetti, Eis")]
    [InlineData("Minze Eis")]
    [InlineData("Erdbeeren, Eis")]
    public void FoodNextToIce_StaysTwoFoods(string line) => Assert.NotEqual(LactoseLoad.High, Matcher.Match(line).Lactose);

    [Theory]
    [InlineData("laktosefreies Erdbeereis")]
    [InlineData("Zitroneneis (laktosefrei)")]
    public void LactoseFreeIce_HasNoLactose(string line) => Assert.Equal(LactoseLoad.None, Matcher.Match(line).Lactose);

    [Fact]
    public void FruitOfTheIce_StillCounts() =>
        Assert.True(Matcher.Match("Erdbeereis").Contains.HasFlag(FoodTraits.Salicylates));
}
