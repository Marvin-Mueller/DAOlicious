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

    private static readonly KnowledgeBase SchnitzelKb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
        """[{ "name": "Schnitzel", "canonical_name": "schnitzel", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }]""", "[]"));

    [Theory]
    [InlineData("Wiener Schnitzel", Breaded | FoodTraits.Egg | FoodTraits.Meat)]
    [InlineData("Wiener Kalbsschnitzel", Breaded | FoodTraits.Egg | FoodTraits.Meat)]
    [InlineData("Schweineschnitzel nach Wiener Art", Breaded | FoodTraits.Egg | FoodTraits.Pork)]
    [InlineData("Pariser Schnitzel", Breaded | FoodTraits.Egg)]
    [InlineData("Mailänder Schnitzel", Breaded | FoodTraits.Egg | FoodTraits.Milk)]
    [InlineData("Münchner Schnitzel", Breaded | FoodTraits.Egg | FoodTraits.Mustard)]
    [InlineData("Schweineschnitzel, Wiener Art", Breaded | FoodTraits.Egg | FoodTraits.Pork)]
    [InlineData("Kalbsschnitzel (Wiener Art)", Breaded | FoodTraits.Egg)]
    [InlineData("Kalbsschnitzel „Wiener Art“", Breaded | FoodTraits.Egg)]
    [InlineData("4 Kalbsschnitzel à 150 g, Wiener Art", Breaded | FoodTraits.Egg)]
    [InlineData("Wiener Schnitzel mit Naturreis", Breaded | FoodTraits.Egg)]
    [InlineData("Wiener Schnitzel mit Naturjoghurt-Dip", Breaded | FoodTraits.Egg)]
    [InlineData("Wiener Schnitzel vom Naturafarm Schwein", Breaded | FoodTraits.Egg)]
    [InlineData("Forelle (Müllerin Art)", Breaded | FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Forelle, Müllerin Art", Breaded | FoodTraits.Fish | FoodTraits.Milk)]
    [InlineData("Paprikaschnitzel", FoodTraits.Meat | FoodTraits.Nightshades)]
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
    [InlineData("unpanierte Wiener Schnitzel", FoodTraits.Gluten)]
    [InlineData("Wiener Schnitzel natur", FoodTraits.Gluten)]
    [InlineData("Kalbsschnitzel mit Würstchen Wiener Art", FoodTraits.Gluten)]
    [InlineData("Kalbsschnitzel aus Holstein", FoodTraits.Egg)]
    [InlineData("Schnitzel Holstein", FoodTraits.Gluten | FoodTraits.Fish)]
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

    /// <summary>The sweet comes ready-made: another nut butter, butter or chocolate in its place fixes nothing.</summary>
    [Theory]
    [InlineData("Peanut Butter Cups")]
    [InlineData("Peanut Butter Ice Cream")]
    [InlineData("Peanut Butter Pretzels")]
    [InlineData("Peanut Butter Cookies")]
    [InlineData("Cashew Butter Cups")]
    public void ASweetWithNutButter_OffersNoSwap(string line) =>
        Assert.Empty(Matcher.Match(line, line).Entries.SelectMany(e => e.Alternatives));

    [Theory]
    [InlineData("Mailänder Schnitzel", KnowledgeGap.Histamine)]
    [InlineData("Münchner Schnitzel", KnowledgeGap.Histamine)]
    [InlineData("Schnitzel Holstein", KnowledgeGap.Histamine)]
    [InlineData("Mailänder\u2011Schnitzel", KnowledgeGap.Histamine)]
    [InlineData("Münchner\u2013Schnitzel", KnowledgeGap.Histamine)]
    [InlineData("Wiener Schnitzel", KnowledgeGap.None)]
    public void ACoatingWithCheeseMustardOrFish_LeavesTheHistamineOpen(string line, KnowledgeGap gap) =>
        Assert.Equal(gap, SchnitzelKb.GapOf("schnitzel", line));

    [Theory]
    [InlineData("Tomaten für die Mailänder Schnitzel")]
    [InlineData("Tomaten für Münchner Schnitzel")]
    public void AFoodForTheDish_KeepsItsOwnHistamine(string line) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("tomate", line));

    [Theory]
    [InlineData("gefüllte Tomaten", KnowledgeGap.Allergens)]
    [InlineData("4 Tomaten, gefüllt", KnowledgeGap.Allergens)]
    [InlineData("4 gefüllte Tomaten (mit Stiel)", KnowledgeGap.Allergens)]
    [InlineData("gefüllte Tomaten, mit Haut", KnowledgeGap.Allergens)]
    [InlineData("gefüllte Tomaten mit Tomatensauce", KnowledgeGap.Unknown)]
    [InlineData("gefüllte Tomaten mit Reis", KnowledgeGap.Histamine)]
    [InlineData("Tomaten, gefüllt mit Tomatensauce", KnowledgeGap.Histamine)]
    [InlineData("Tomaten gefüllt mit Deckel", KnowledgeGap.Allergens)]
    [InlineData("Tomaten, gefüllt mit Sauce", KnowledgeGap.Allergens)]
    [InlineData("Tomaten, gefüllt mit Strunk", KnowledgeGap.Allergens)]
    [InlineData("Tomaten gefüllt mit grünem Stiel", KnowledgeGap.Allergens)]
    [InlineData("gefüllte Tomaten (mit Hackfleisch)", KnowledgeGap.Histamine)]
    [InlineData("mit Hackfleisch gefüllte Tomaten", KnowledgeGap.None)]
    [InlineData("Tomaten", KnowledgeGap.None)]
    [InlineData("1 Glas Tomaten, halb gefüllt", KnowledgeGap.None)]
    [InlineData("1 gehäuft gefüllter EL Tomaten", KnowledgeGap.None)]
    [InlineData("1 gefülltes Glas Tomaten", KnowledgeGap.None)]
    public void AFillingWithoutAName_OpensTheAllergens(string line, KnowledgeGap gap) =>
        Assert.Equal(gap, Kb.GapOf("tomate", line));
}
