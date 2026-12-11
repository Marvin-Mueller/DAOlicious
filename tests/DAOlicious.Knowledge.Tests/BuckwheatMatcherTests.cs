using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Buckwheat at ingest: its flour, groats, noodles and dishes carry the trait, wheat does not,
/// and galettes and blinis only "depend on the product".
/// </summary>
public class BuckwheatMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("200 g Buchweizenmehl")]
    [InlineData("150 g Buchweizen")]
    [InlineData("250 g Soba-Nudeln")]
    [InlineData("200 g Buchweizennudeln")]
    [InlineData("300 g Pizzoccheri")]
    [InlineData("200 g Kasha")]
    [InlineData("100 g Heidenmehl")]
    public void BuckwheatFoods_CarryTheTrait(string line)
    {
        Assert.True(Matcher.Match(string.Empty, line).Contains.HasFlag(FoodTraits.Buckwheat));
    }

    [Theory]
    [InlineData("200 g Weizenmehl")]
    [InlineData("200 g Mehl")]
    [InlineData("100 g Hirse")]
    [InlineData("2 Kartoffelgaletten")]
    public void OtherFoods_DoNot(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Buckwheat));
        Assert.False(match.MayContain.HasFlag(FoodTraits.Buckwheat));
    }

    [Fact]
    public void Buckwheat_IsGlutenFree()
    {
        var match = Matcher.Match(string.Empty, "200 g Buchweizenmehl");
        Assert.False(match.Contains.HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("4 Galettes")]
    [InlineData("12 Blinis")]
    public void GalettesAndBlinis_DependOnTheProduct(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Buckwheat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Buckwheat));
    }

    [Theory]
    [InlineData("200 g Buchweizenmehl", "Reismehl")]
    [InlineData("250 g Soba-Nudeln", "Reisnudeln")]
    [InlineData("150 g Buchweizen", "Hirse")]
    public void Swaps_FixBuckwheat(string line, string swap)
    {
        var alternatives = Matcher.Match(string.Empty, line).HeadEntries.SelectMany(e => e.Alternatives);
        var found = Assert.Single(alternatives, a => a.ToDisplay == swap);
        Assert.True(found.FixesTraits.HasFlag(FoodTraits.Buckwheat));
    }
}
