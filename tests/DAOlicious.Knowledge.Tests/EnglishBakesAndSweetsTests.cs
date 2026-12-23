using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Brioche, scones, pancakes, marshmallows and Smarties were unknown, "Mäusespeck" was bacon and "Schokolinsen"
/// were lentils (backlog unknown-bakes-more).
/// </summary>
public class EnglishBakesAndSweetsTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Brioche", FoodTraits.Gluten, "Glutenfreie Brioche")]
    [InlineData("Brioche", FoodTraits.Wheat, "Glutenfreie Brioche ohne Weizenstärke")]
    [InlineData("Brioche", FoodTraits.Egg, "Vegane Brioche")]
    [InlineData("Scones", FoodTraits.Gluten, "Glutenfreie Scones")]
    [InlineData("Pancakes", FoodTraits.Gluten, "Glutenfreie Pancakes")]
    [InlineData("Marshmallows", FoodTraits.Meat, "Vegane Marshmallows")]
    public void EachFood_HasASwapThatFits(string ingredient, FoodTraits avoid, string expected)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = avoid };
        var line = new RecipeIngredient("200 g " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(expected, VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings])?.ToDisplay);
    }

    [Theory]
    [InlineData("Mäusespeck")]
    [InlineData("Maeusespeck")]
    [InlineData("Mausespeck")]
    [InlineData("Mäuse-Speck")]
    [InlineData("Mäuse Speck")]
    [InlineData("Marshmellows")]
    [InlineData("Mini-Marshmallows")]
    public void EveryNameOfMarshmallows_IsTheSameSweet(string name)
    {
        var expected = Matcher.Match("marshmallow", string.Empty);
        var match = Matcher.Match(name, "100 g " + name);

        Assert.Equal((expected.Contains, expected.MayContain), (match.Contains, match.MayContain));
        Assert.True(match.Contains.HasFlag(FoodTraits.Meat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Pork | FoodTraits.Fish));
        // No bacon: its rating is gone, and nothing else is known.
        Assert.True(Kb.GapOf(name, "100 g " + name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    [Theory]
    [InlineData("Vegane Marshmallows")]
    [InlineData("Veganer Mäusespeck")]
    public void VeganMarshmallows_HoldNoGelatineAndNoPlantProtein(string name)
    {
        var match = Matcher.Match(name, name);

        Assert.Equal(FoodTraits.Fructose, match.Contains);
        Assert.Equal(FoodTraits.None, match.MayContain & (FoodTraits.Meat | FoodTraits.Pork | FoodTraits.Fish | FoodTraits.Egg | FoodTraits.Soy));
    }

    [Theory]
    [InlineData("Schokolinsen")]
    [InlineData("Schoko-Linsen")]
    [InlineData("Schoko Linsen")]
    [InlineData("Schokoladenlinsen")]
    [InlineData("Schokoladelinsen")]
    [InlineData("Kakaolinsen")]
    [InlineData("Kakao-Linsen")]
    [InlineData("Schokoladen-Linsen")]
    [InlineData("Schokoladen Linsen")]
    [InlineData("Schokolade-Linsen")]
    [InlineData("Schokolinse")]
    [InlineData("Schoko-Linse")]
    [InlineData("Schokoladenlinse")]
    [InlineData("Schokoladelinse")]
    [InlineData("Kakaolinse")]
    [InlineData("bunte Schokolinsen")]
    [InlineData("Mini-Schokolinsen")]
    public void ChocolateDrops_AreNoLentils(string name)
    {
        var match = Matcher.Match(name, "50 g " + name);

        Assert.Equal(FoodTraits.Milk | FoodTraits.Nickel, match.Contains);
        Assert.Equal(FoodTraits.None, match.MayContain & (FoodTraits.Lentil | FoodTraits.Legumes));
        Assert.Equal(LactoseLoad.High, match.Lactose);
        Assert.Equal(Histamine("Schokolade"), Histamine(name));
    }

    [Theory]
    [InlineData("Linsen, Schokolade")]
    [InlineData("Schokolade, Linsen")]
    [InlineData("Schokolade Linsen")]
    [InlineData("Schoko-Linsen-Kuchen")]
    [InlineData("Schoko-Linsenkuchen")]
    public void ChocolateNextToLentils_KeepsTheLentils(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Lentil | FoodTraits.Nickel));

    [Theory]
    [InlineData("Kartoffelpuffer")]
    [InlineData("Kartoffel-Puffer")]
    [InlineData("Kartoffel Puffer")]
    public void PotatoPancakes_ReadLikeReibekuchen(string name)
    {
        var expected = Matcher.Match("reibekuchen", string.Empty);
        var match = Matcher.Match(name, "8 " + name);

        Assert.Equal((expected.Contains, expected.MayContain), (match.Contains, match.MayContain));
    }

    [Fact]
    public void PancakeSyrup_HoldsNoBatter()
    {
        foreach (var name in new[] { "Pancakesirup", "Pancake-Sirup", "Pancake Sirup" })
        {
            Assert.Equal(FoodTraits.None, Matcher.Match(name, name).Contains);
        }
    }

    [Theory]
    [InlineData("Zucchinipuffer")]
    [InlineData("Gemüsepuffer")]
    [InlineData("Linsenpuffer")]
    [InlineData("Puffer")]
    public void PuffersThatMayHoldCheese_AreNotHiddenForLactose(string name)
    {
        var line = new RecipeIngredient("4 " + name, name, null, StructuralRole.Defining, CookingContext.Searing);

        Assert.NotEqual(Verdict.Red, new RecipeScorer(Kb, Kb).Score([line], new IntoleranceSettings(false, true, false)).Verdict);
    }

    [Fact]
    public void PlainPuffer_MayBePotato() =>
        Assert.True(Matcher.Match("Puffer", "8 Puffer").MayContain.HasFlag(FoodTraits.Nightshades));

    private static HistamineProfile? Histamine(string name) => Kb.LookupProfile(name, "50 g " + name)?.Histamine;
}
