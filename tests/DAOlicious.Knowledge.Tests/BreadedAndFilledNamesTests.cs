using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Names that say how a food is coated or filled, and English nut butters that hold no butter.</summary>
public sealed class BreadedAndFilledNamesTests
{
    private const FoodTraits Breaded = FoodTraits.Gluten | FoodTraits.Wheat;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
        """[{ "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }]""", "[]"));

    [Theory]
    [InlineData("Wiener Schnitzel", Breaded | FoodTraits.Egg | FoodTraits.Meat)]
    [InlineData("Wiener Kalbsschnitzel", Breaded | FoodTraits.Egg | FoodTraits.Meat)]
    [InlineData("Schweineschnitzel nach Wiener Art", Breaded | FoodTraits.Egg | FoodTraits.Pork)]
    [InlineData("Pariser Schnitzel", Breaded | FoodTraits.Egg)]
    [InlineData("Seezunge meunière", Breaded | FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Scholle nach Müllerinnen Art", Breaded | FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Egli-Chnusperli", Breaded)]
    [InlineData("Back-Camembert", Breaded | FoodTraits.Milk)]
    [InlineData("Peanut Butter Pretzels", Breaded | FoodTraits.Peanut)]
    public void ACoatedDish_HoldsItsCoating(string line, FoodTraits expected) =>
        Assert.Equal(expected, Matcher.Match(line, line).Contains & expected);

    [Theory]
    [InlineData("Wiener Würstchen", FoodTraits.Egg)]
    [InlineData("Kalbsschnitzel", FoodTraits.Gluten)]
    [InlineData("Wiener Schnitzel unpaniert", FoodTraits.Gluten)]
    [InlineData("vegane Wiener Schnitzel", FoodTraits.Egg | FoodTraits.Meat)]
    [InlineData("glutenfreie Wiener Schnitzel", FoodTraits.Gluten)]
    [InlineData("Backerbsen", FoodTraits.Pea)]
    public void WhatIsNotInTheDish_IsNotAdded(string line, FoodTraits absent) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(line, line).Contains & absent);

    [Theory]
    [InlineData("Peanut Butter", FoodTraits.Peanut)]
    [InlineData("peanutbutter", FoodTraits.Peanut)]
    [InlineData("Cashew-Butter", FoodTraits.Cashew)]
    [InlineData("Hazelnut Butter", FoodTraits.Hazelnut)]
    [InlineData("Sesame Seed Butter", FoodTraits.Sesame)]
    public void AnEnglishNutButter_IsTheNutAndNoButter(string line, FoodTraits nut)
    {
        var traits = Matcher.Match(line, line).Contains;

        Assert.Equal(nut, traits & (nut | FoodTraits.Milk));
    }

    [Theory]
    [InlineData("Garlic Butter")]
    [InlineData("Peanut Butter Cups")]
    [InlineData("Peanut Butter Chips")]
    [InlineData("Peanut Butter Ice Cream")]
    [InlineData("Peanut Butter Pretzels")]
    [InlineData("Peanut Butter Cookies")]
    [InlineData("Peanut Butter und Butter")]
    [InlineData("Butter")]
    public void RealButterAndMilkChocolate_KeepTheMilk(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("gefüllte Tomaten", KnowledgeGap.Allergens)]
    [InlineData("4 Tomaten, gefüllt", KnowledgeGap.Allergens)]
    [InlineData("mit Hackfleisch gefüllte Tomaten", KnowledgeGap.None)]
    [InlineData("Tomaten", KnowledgeGap.None)]
    [InlineData("1 Glas Tomaten, halb gefüllt", KnowledgeGap.None)]
    [InlineData("1 gehäuft gefüllter EL Tomaten", KnowledgeGap.None)]
    [InlineData("1 gefülltes Glas Tomaten", KnowledgeGap.None)]
    public void AFillingWithoutAName_OpensTheAllergens(string line, KnowledgeGap gap) =>
        Assert.Equal(gap, Kb.GapOf("tomate", line));
}
