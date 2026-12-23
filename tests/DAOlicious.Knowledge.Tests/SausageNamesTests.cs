using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Cervelat, Wiener and Frankfurter under all their names, and of which animal they are [WURST].</summary>
public class SausageNamesTests
{
    private const FoodTraits Kinds = FoodTraits.MammalMeat | FoodTraits.Pork;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("4 Wiener")]
    [InlineData("4 Paar Wiener")]
    [InlineData("4 Wiener (à 50 g)")]
    [InlineData("4 Wiener klein geschnitten")]
    [InlineData("4 Wiener - in Scheiben")]
    [InlineData("4 Mini-Wiener")]
    [InlineData("4 Wienerle")]
    [InlineData("4 Frankfurterli")]
    [InlineData("4 Geflügelwiener")]
    [InlineData("4 Geflügel Wiener")]
    [InlineData("4 Wiener vom Geflügel")]
    [InlineData("4 Putenfrankfurter")]
    [InlineData("2 Poulet-Cervelat")]
    [InlineData("2 Hühnercervelats")]
    [InlineData("2 Truthahn Servelas")]
    [InlineData("2 Cervelat vom Poulet")]
    [InlineData("2 Cervelats aus Schweizer Poulet")]
    [InlineData("100 g Puten-Zervelatwurst")]
    [InlineData("2 Poulet-Landjäger")]
    [InlineData("2 Geflügelsalsiz")]
    public void SausageOfNoMammal_DependsOnTheProduct(string line)
    {
        var match = Matcher.Match(line);

        Assert.Equal(FoodTraits.Meat, match.Contains & (FoodTraits.Meat | Kinds));
        Assert.Equal(Kinds, match.MayContain & Kinds);
    }

    [Theory]
    [InlineData("4 Cervelas")]
    [InlineData("2 Servela")]
    [InlineData("1 Zervelat")]
    [InlineData("4 Rindswiener")]
    [InlineData("4 Wiener vom Rind")]
    [InlineData("2 Kalbs-Cervelas")]
    [InlineData("2 Cervelat oder Poulet-Cervelat")]
    [InlineData("2 Cervelats, 200 g Poulet")]
    [InlineData("2 Cervelat und Poulet")]
    [InlineData("2 Cervelat mit Poulet")]
    public void SausageOfAMammal_KeepsMammalMeatAndMayBePork(string line)
    {
        var match = Matcher.Match(line);

        Assert.Equal(FoodTraits.MammalMeat, match.Contains & Kinds);
        Assert.Equal(FoodTraits.Pork, match.MayContain & Kinds);
    }

    [Fact]
    public void CanonicalNameWithoutTheAnimal_LeavesTheWordToTheLine()
    {
        var match = Matcher.Match("cervelats", "2 Cervelats (Poulet)");

        Assert.Equal(FoodTraits.None, match.Contains & Kinds);
        Assert.Equal(Kinds, match.MayContain & Kinds);
    }

    [Theory]
    [InlineData("1 heller Wiener Boden")]
    [InlineData("1 Wienerboden")]
    [InlineData("250 g Wiener Griessler")]
    [InlineData("1 Wiener Melange")]
    [InlineData("1 Tasse Kaffee, Wiener Art")]
    [InlineData("4 Wiener Brötchen")]
    [InlineData("1 Frankfurter Kranz")]
    [InlineData("1 Bund Frankfurter Kräuter")]
    [InlineData("4 vegane Wiener")]
    [InlineData("4 Tofu-Wiener")]
    public void CityWordOrPlantSausage_IsNoMeat(string line)
    {
        var match = Matcher.Match(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | Kinds));
    }

    [Theory]
    [InlineData("Wiener Schnitzel vom Kalb")]
    [InlineData("Wiener-Schnitzel vom Kalb")]
    [InlineData("Kalbsschnitzel nach Wiener Art")]
    public void WienerSchnitzelOfVeal_IsNoSausage(string line) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(line).MayContain & FoodTraits.Pork);

    [Theory]
    [InlineData("4 Kalbswiener")]
    [InlineData("4 Kalbs-Wiener")]
    [InlineData("4 Kalbs Wienerli")]
    public void VealWiener_MayHoldMilk(string line) =>
        Assert.True(Matcher.Match(line).MayContain.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("wiener")]
    [InlineData("geflügelwiener")]
    [InlineData("rinds-wiener")]
    [InlineData("frankfurter")]
    [InlineData("poulet cervelas")]
    [InlineData("cervelat vom poulet")]
    [InlineData("wiener vom geflügel")]
    [InlineData("wurst vom rind")]
    [InlineData("salami aus rindfleisch")]
    public void Histamine_IsThatOfTheSausageNotOfFreshMeat(string canonical)
    {
        if (!TestSighi.HasFullList)
        {
            return; // the demo list has no sausages
        }

        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical)?.Histamine.Class);
    }
}
