using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"Pouletbrust ohne Haut paniert": what was done to the food is not left out with the skin.</summary>
public sealed class PreparedBehindExclusionTests
{
    private const string SighiFixture = """
        [
          { "name": "Rindfleisch (frisch)", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Geflügelfleisch (frisch)", "canonical_name": "geflügelfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Tofu", "canonical_name": "tofu", "category": "Other", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mariniertes Fleisch", "canonical_name": "mariniertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("Pouletbrust ohne Haut paniert")]
    [InlineData("Pouletbrust, ohne Haut paniert")]
    [InlineData("Schweinsschnitzel ohne Knochen paniert")]
    [InlineData("Lachsfilet ohne Haut und Gräten fertig paniert")]
    [InlineData("Pouletbrust ohne Haut und paniert")]
    [InlineData("Schnitzel ohne Ei paniert")]
    [InlineData("Pouletbrust ohne Haut bemehlt")]
    public void BreadingBehindAnExclusion_HoldsGluten(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("Pouletbrust ohne Haut nicht paniert")]
    [InlineData("Pouletbrust ohne Haut unpaniert")]
    [InlineData("Pouletbrust ohne panierte Haut")]
    [InlineData("Pouletbrust ohne Panade")]
    [InlineData("Pouletbrust ohne Haut glutenfrei paniert")]
    public void NoBreadingOrOneWithoutGluten_HoldsNone(string line) =>
        Assert.False(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Gluten));

    [Fact]
    public void WhatTheLineExcludes_IsStillLeftOut()
    {
        var match = Matcher.Match("Schnitzel ohne Ei paniert", "Schnitzel ohne Ei paniert");

        Assert.False(match.MayContain.HasFlag(FoodTraits.Egg));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Milk));
    }

    [Theory]
    [InlineData("rindfleisch ohne knochen mariniert", ToleranceClass.Avoid)]
    [InlineData("pouletbrust ohne haut mariniert", ToleranceClass.Avoid)]
    [InlineData("rindfleisch ohne knochen paniert", ToleranceClass.WellTolerated)]
    [InlineData("rindfleisch ohne knochen nicht mariniert", ToleranceClass.WellTolerated)]
    [InlineData("tofu ohne zusätze mariniert", ToleranceClass.Uncertain)]
    public void Histamine_KnowsMarinatedMeatAndElseGoesByTheFood(string name, ToleranceClass expected) =>
        Assert.Equal(expected, Knowledge.LookupProfile(name)?.Histamine.Class);
}
