using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>What a bought marinade may hold.</summary>
public sealed class BoughtMarinadeTests
{
    private const FoodTraits Marinade = FoodTraits.Mustard | FoodTraits.Celery | FoodTraits.Soy | FoodTraits.Gluten
        | FoodTraits.Wheat | FoodTraits.Nightshades | FoodTraits.Sulphites;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("mariniertes Pouletbrust")]
    [InlineData("marinierte Pouletbrust")]
    [InlineData("mariniertes Schweinssteak")]
    [InlineData("Schweinenackensteaks, mariniert")]
    [InlineData("Rindfleisch (mariniert)")]
    [InlineData("RINDFLEISCH MARINIERT")]
    [InlineData("vormariniertes Rindfleisch")]
    [InlineData("Kräuter-marinierte Pouletbrust")]
    [InlineData("Reis mit marinierter Pouletbrust")]
    [InlineData("Pouletbrust in Kräutermarinade")]
    [InlineData("Schweinssteak in der Marinade")]
    [InlineData("Pouletbrust an Marinade")]
    [InlineData("Pouletbrust an Kräutermarinade")]
    [InlineData("1 Packung marinierte Pouletbrust")]
    [InlineData("500 g Pouletbrust, fertig mariniert")]
    [InlineData("500 g vormarinierte Pouletbrust")]
    [InlineData("500 g gekaufte marinierte Pouletbrust")]
    [InlineData("500 g Pouletbrust, vom Metzger mariniert")]
    [InlineData("500 g Pouletbrust, mariniert (gekauft)")]
    [InlineData("Rindfleisch in Öl mariniert")]
    [InlineData("marinierter Lachs")]
    [InlineData("marinierte Crevetten")]
    [InlineData("marinierte und gewürzte Pouletbrust")]
    [InlineData("marinierte, zarte Pouletbrust")]
    [InlineData("Pouletbrust, marinierte")]
    [InlineData("Pouletbrust mit Oliven, mariniert")]
    [InlineData("fertig mariniert: Pouletbrust")]
    [InlineData("in Marinade eingelegte Pouletbrust")]
    [InlineData("marinierte zarte und saftige Pouletbrust")]
    [InlineData("4 marinierte Filets")]
    [InlineData("4 marinierte Nuggets")]
    [InlineData("Pouletbrust, ohne Haut mariniert")]
    [InlineData("Pouletbrust (ohne Haut mariniert)")]
    [InlineData("Fleisch ohne Knochen mariniert")]
    [InlineData("Pouletbrust ohne Haut und Knochen vormariniert")]
    [InlineData("Pouletbrust ohne Haut und mariniert")]
    [InlineData("Pouletbrust ohne Haut in Öl mariniert")]
    [InlineData("Pouletbrust ohne Haut in Kräutermarinade")]
    public void MarinatedMeatAndFish_MayHoldWhatMarinadesHold(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(Marinade, (match.Contains | match.MayContain) & Marinade);
        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.Fish));
        Assert.False(match.Contains.HasFlag(FoodTraits.Mustard));
    }

    [Theory]
    [InlineData("marinierter Tofu")]
    [InlineData("Tempeh, mariniert")]
    [InlineData("veganes Pouletschnitzel, mariniert")]
    public void MarinatedPlantProtein_MayHoldTheSameButNoFish(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(Marinade, (match.Contains | match.MayContain) & Marinade);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Fish));
    }

    [Theory]
    [InlineData("Pouletbrust")]
    [InlineData("unmarinierte Pouletbrust")]
    [InlineData("Pouletbrust, nicht mariniert")]
    [InlineData("Pouletbrust zum Marinieren")]
    [InlineData("Pouletbrust, selbst mariniert")]
    [InlineData("Pouletbrust in selbstgemachter Marinade")]
    [InlineData("Pouletbrust an selbstgemachter Marinade")]
    [InlineData("Pouletbrust ohne Marinade")]
    [InlineData("Pouletbrust ohne marinierte Oliven")]
    [InlineData("Pouletbrust ohne marinierte Haut")]
    [InlineData("Pouletbrust ohne Haut nicht mariniert")]
    [InlineData("Pouletbrust ohne Haut unmariniert")]
    [InlineData("Pouletbrust ohne Haut selbst mariniert")]
    [InlineData("Pouletbrust ohne Haut in selbstgemachter Marinade")]
    [InlineData("Salat ohne Poulet mariniert")]
    [InlineData("Pouletbrust ohne Senf mariniert")]
    [InlineData("Rosmarin und Pouletbrust")]
    [InlineData("marinierte Peperoni")]
    [InlineData("Pouletbrust mit marinierten Oliven")]
    [InlineData("Pouletbrust und marinierte Peperoni")]
    [InlineData("Pouletbrust, marinierte Artischocken")]
    [InlineData("Salat mit Thunfisch und marinierten Tomaten")]
    [InlineData("marinierte Oliven mit Pouletbrust")]
    [InlineData("marinierte zarte Oliven und Pouletbrust")]
    [InlineData("Gurken in Fischsauce mariniert")]
    [InlineData("Zwiebeln, in Rinderbouillon mariniert")]
    public void OtherLines_GetNoneOfIt(string line) =>
        Assert.False(Matcher.Match(line, line).MayContain.HasFlag(FoodTraits.Mustard));

    [Fact]
    public void WhatTheLineExcludes_IsNotInTheMarinade()
    {
        var withoutMustard = Matcher.Match("marinierte pouletbrust ohne senf", "marinierte Pouletbrust ohne Senf");
        var glutenFree = Matcher.Match("glutenfreie marinierte pouletbrust", "glutenfreie marinierte Pouletbrust");

        Assert.False(withoutMustard.MayContain.HasFlag(FoodTraits.Mustard));
        Assert.True(withoutMustard.MayContain.HasFlag(FoodTraits.Celery));
        Assert.False(glutenFree.MayContain.HasFlag(FoodTraits.Gluten));
        Assert.True(glutenFree.MayContain.HasFlag(FoodTraits.Mustard));
    }

    [Theory]
    [InlineData("wildfilet", "Wildfilet vom Hirsch, mariniert")]
    [InlineData("hackfleisch", "mariniertes Hackfleisch vom Rind")]
    public void NamedAnimal_StaysNoPorkInAMarinade(string name, string line) =>
        Assert.False(Matcher.Match(name, line).MayContain.HasFlag(FoodTraits.Pork));

    [Fact]
    public void FreeFromWordOfAnotherFood_LeavesTheMarinadeOpen()
    {
        const string line = "glutenfreie Nudeln und marinierte Pouletbrust";

        Assert.True(Matcher.Match(line, line).MayContain.HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("marinierte Pouletbrust mit Fischsauce", FoodTraits.Fish)]
    [InlineData("marinierte Pouletbrust und marinierter Lachs", FoodTraits.Fish)]
    public void SwapForTheOtherFood_LeavesTheFishOfTheMarinadeOpen(string line, FoodTraits kept) =>
        Assert.DoesNotContain(Knowledge.FindAll(line, line, CookingContext.Any), s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(kept));

    [Theory]
    [InlineData("paniertes mariniertes schweinsschnitzel", "paniertes schweinsschnitzel")]
    [InlineData("marinierte pouletbrust mit brot", "pouletbrust mit brot")]
    public void GlutenFreeSwapNextToTheMarinade_LeavesItsGlutenOpen(string line, string plain)
    {
        Assert.DoesNotContain(Knowledge.FindAll(line, line, CookingContext.Any),
            s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten));
        Assert.Contains(Knowledge.FindAll(plain, plain, CookingContext.Any),
            s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten));
    }
}
