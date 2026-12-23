using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>What a bought marinade may hold, and when the recipe makes the marinade itself.</summary>
public sealed class BoughtMarinadeTests
{
    private const FoodTraits Marinade = FoodTraits.Mustard | FoodTraits.Celery | FoodTraits.Soy | FoodTraits.Gluten
        | FoodTraits.Wheat | FoodTraits.Nightshades | FoodTraits.Sulphites;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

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
    [InlineData("Rindfleisch in Öl mariniert")]
    [InlineData("marinierter Lachs")]
    [InlineData("marinierte Crevetten")]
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
    [InlineData("Pouletbrust ohne Marinade")]
    [InlineData("Pouletbrust ohne marinierte Oliven")]
    [InlineData("Rosmarin und Pouletbrust")]
    [InlineData("marinierte Peperoni")]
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
    [InlineData("pouletbrust mariniert", "Poulet mit Joghurt, Ingwer und der Hälfte des Garam Masala marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust in Streifen schneiden und mit Joghurt und Paprikapulver marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust waschen, trocken tupfen, 30 Minuten marinieren.")]
    [InlineData("pouletbrust mariniert", "Ofen vorheizen. Mariniere die Pouletbrust mit Öl und Senf.")]
    [InlineData("marinierter lachs", "Lachs in Würfel schneiden und 20 Minuten in der Teriyaki-Sauce marinieren.")]
    [InlineData("mariniertes rindfleisch", "Das Fleisch über Nacht marinieren.")]
    public void StepThatMarinatesTheFood_MakesTheMarinade(string name, string step)
    {
        var note = OwnMarinade.Note(name, name, [step], () => true);

        Assert.EndsWith("selbst mariniert", note, StringComparison.Ordinal);
        Assert.False(Matcher.Match(name, note).MayContain.HasFlag(FoodTraits.Mustard));
    }

    [Theory]
    [InlineData("Gemüse mit Öl marinieren und mit dem Poulet braten.")]
    [InlineData("Poulet anbraten und das Gemüse marinieren.")]
    [InlineData("Poulet anbraten, Gemüse mit Öl marinieren.")]
    [InlineData("Poulet anbraten. Gemüse marinieren.")]
    [InlineData("Für das Poulet das Gemüse marinieren.")]
    [InlineData("Die marinierte Pouletbrust auspacken und die Zwiebeln marinieren.")]
    [InlineData("Das marinierte Poulet anbraten.")]
    [InlineData("Poulet nicht mehr marinieren.")]
    [InlineData("Wer kein fertiges Poulet bekommt, kann das Poulet selbst marinieren.")]
    [InlineData("Rindfleisch mit Senf marinieren.")]
    [InlineData("Tofu marinieren.")]
    [InlineData("Poulet aus der Marinade nehmen.")]
    public void AnyOtherStep_LeavesTheLineAsBought(string step) =>
        Assert.Equal("Pouletbrust, mariniert", OwnMarinade.Note("pouletbrust mariniert", "Pouletbrust, mariniert", [step], () => true));

    [Fact]
    public void TheMeatOfAStep_IsOnlyThisLineWhenNoOtherHoldsMeat() =>
        Assert.Equal("mariniertes Rindfleisch", OwnMarinade.Note("mariniertes rindfleisch", "mariniertes Rindfleisch", ["Das Fleisch marinieren."], () => false));

    [Fact]
    public void LineWithoutMarinade_StaysAsWritten() =>
        Assert.Equal("Pouletbrust", OwnMarinade.Note("pouletbrust", "Pouletbrust", ["Pouletbrust mit Öl marinieren."], () => true));

    [Theory]
    [InlineData("paniertes mariniertes schweinsschnitzel", "paniertes schweinsschnitzel")]
    [InlineData("marinierte pouletbrust mit brot", "pouletbrust mit brot")]
    public void GlutenFreeSwapNextToTheMarinade_LeavesItsGlutenOpen(string line, string plain)
    {
        var knowledge = KnowledgeBase.Create(TestSighi.Load());

        Assert.DoesNotContain(knowledge.FindAll(line, line, CookingContext.Any),
            s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten));
        Assert.Contains(knowledge.FindAll(plain, plain, CookingContext.Any),
            s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten));
    }
}
