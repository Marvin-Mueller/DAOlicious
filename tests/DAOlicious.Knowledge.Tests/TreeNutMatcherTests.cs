using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Single tree nuts in the trait matcher (wish 10a); real lines are in the golden set.</summary>
public class TreeNutMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Fact]
    public void EveryEntryWithASingleNut_AlsoCarriesNuts()
    {
        foreach (var entry in Matcher.Entries.Where(e => ((e.Contains | e.MayContain) & TreeNutKinds.All) != FoodTraits.None))
        {
            Assert.True((entry.Contains | entry.MayContain).HasFlag(FoodTraits.TreeNuts), entry.Key);
        }
    }

    [Fact]
    public void NamedNutAndGenericNuts_InOneLine()
    {
        var match = Matcher.Match(string.Empty, "100 g Mandeln und Nüsse, gemischt");

        Assert.Equal(FoodTraits.TreeNuts | FoodTraits.Almond, match.Contains);
        Assert.Equal(TreeNutKinds.All & ~FoodTraits.Almond, match.MayContain);
    }

    [Fact]
    public void WithoutNuts_RemovesEverySingleNut()
    {
        var match = Matcher.Match(string.Empty, "Müsli ohne Nüsse");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (TreeNutKinds.All | FoodTraits.TreeNuts));
    }

    [Theory]
    [InlineData("Muskatnüsse")]
    [InlineData("Kokosnüsse")]
    [InlineData("Erdmandeln")]
    [InlineData("Mandarinen")]
    public void NotTreeNuts(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (TreeNutKinds.All | FoodTraits.TreeNuts));
    }
}
