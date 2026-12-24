using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"Pouletbrust zum Anbraten mit Speck": what stands behind a purpose is in the line, the purpose itself is not.</summary>
public sealed class PurposeThenFoodTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Pouletbrust zum Anbraten mit Speck", FoodTraits.Pork)]
    [InlineData("Reis zum Servieren mit Sojasauce", FoodTraits.Soy | FoodTraits.Gluten)]
    [InlineData("Öl zum Braten mit Butter", FoodTraits.Milk)]
    [InlineData("Butter zum Einfetten und Paniermehl", FoodTraits.Gluten)]
    [InlineData("Öl zum Braten oder Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten + Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten und Backen mit Butter", FoodTraits.Milk)]
    [InlineData("Brot ohne Ei zum Servieren und Butter", FoodTraits.Milk)]
    [InlineData("Reis zur Suppe mit Sellerie", FoodTraits.Celery)]
    public void FoodBehindAPurpose_IsInTheLine(string line, FoodTraits expected)
    {
        Assert.Equal(expected, Matcher.Match(line, line).Contains & expected);
        Assert.Equal(expected, Matcher.Match(string.Empty, line).Contains & expected);
    }

    [Theory]
    [InlineData("Öl zum Kochen und Braten")]
    [InlineData("Öl zum Braten oder Backen")]
    [InlineData("Öl zum Braten und zum Backen")]
    [InlineData("Öl zum Fleisch")]
    public void ThePurposeItself_IsNoFood(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | FoodTraits.Gluten));
    }

    [Fact]
    public void AnExampleBehindTheFood_StaysAnExample()
    {
        const string line = "Gemüse zum Beispiel Lauch und Sellerie";

        Assert.False(Matcher.Match("gemüse", line).Contains.HasFlag(FoodTraits.Celery));
    }
}
