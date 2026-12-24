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
    [InlineData("Brot zum Servieren ohne Nüsse mit Butter", FoodTraits.Milk)]
    [InlineData("Brot zum Servieren ohne Nüsse und 20 g Butter", FoodTraits.Milk)]
    [InlineData("Öl zum Braten ersatzweise Butter", FoodTraits.Milk)]
    [InlineData("Reis zum Fleisch und Speck", FoodTraits.Pork)]
    [InlineData("Zitrone zum Beträufeln von Avocado und 100 g Lachs", FoodTraits.Fish)]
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

    [Theory]
    [InlineData("Brot zum Servieren ohne Nüsse und Soja", "brot", FoodTraits.Soy)]
    [InlineData("Öl zum Braten ohne Butter und Milch", "öl", FoodTraits.Milk)]
    [InlineData("Brot zum Toasten ohne Milch und Ei", "brot", FoodTraits.Egg)]
    [InlineData("Margarine zum Backen statt Butter oder Sahne", "margarine", FoodTraits.Milk)]
    [InlineData("Gemüse zum Grillen z.B. Zucchini und Sellerie", "gemüse", FoodTraits.Celery)]
    [InlineData("Gemüse zum Grillen zum Beispiel Zucchini und Sellerie", "gemüse", FoodTraits.Celery)]
    [InlineData("Gemüse zum Grillen wie Zucchini und Sellerie", "gemüse", FoodTraits.Celery)]
    [InlineData("Sauce zum Fleisch oder Fisch", "sauce", FoodTraits.Fish)]
    [InlineData("Zitrone zum Beträufeln von Avocado und Lachs", "zitrone", FoodTraits.Fish)]
    public void WhatIsLeftOutReplacedOrServed_IsNotContained(string line, string name, FoodTraits absent)
    {
        Assert.Equal(FoodTraits.None, Matcher.Match(name, line).Contains & absent);
    }

    [Fact]
    public void AnExampleBehindTheFood_StaysAnExample()
    {
        const string line = "Gemüse zum Beispiel Lauch und Sellerie";

        Assert.False(Matcher.Match("gemüse", line).Contains.HasFlag(FoodTraits.Celery));
    }
}
