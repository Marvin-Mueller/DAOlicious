using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"Pouletbrust ohne Haut paniert": what was done to the food is not left out with the skin.</summary>
public sealed class PreparedBehindExclusionTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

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
    [InlineData("rindfleisch ohne knochen mariniert", "rindfleisch mariniert")]
    [InlineData("pouletbrust ohne haut mariniert", "pouletbrust mariniert")]
    [InlineData("rindfleisch ohne knochen paniert", "rindfleisch ohne knochen")]
    [InlineData("rindfleisch ohne knochen nicht mariniert", "rindfleisch ohne knochen")]
    [InlineData("tofu ohne zusätze mariniert", "tofu")]
    public void Histamine_KnowsMarinatedMeatAndElseGoesByTheFood(string name, string ratedAs) =>
        Assert.Equal(Knowledge.LookupProfile(ratedAs)?.Histamine.Class, Knowledge.LookupProfile(name)?.Histamine.Class);

    [Fact]
    public void MarinatedMeat_IsNotRatedAsThePlainMeat() =>
        Assert.NotEqual(
            Knowledge.LookupProfile("rindfleisch")?.Histamine.Class,
            Knowledge.LookupProfile("rindfleisch ohne knochen mariniert")?.Histamine.Class);
}
