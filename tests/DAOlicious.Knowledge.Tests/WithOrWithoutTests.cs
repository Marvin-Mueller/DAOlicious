using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"mit oder ohne": what the optional food holds depends on the product, and nothing in front of it takes that away.</summary>
public sealed class WithOrWithoutTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    private static readonly string[] FishAndMeat = ["rindfleisch", "hähnchenbrust", "forelle", "kabeljau", "lachs"];

    private static TraitMatch Match(string line) => Matcher.Match(line, line);

    /// <summary>An optional food may hold everything that the same food behind a plain "mit" holds.</summary>
    [Theory]
    [InlineData("reis")]
    [InlineData("suppe ohne fleisch")]
    [InlineData("müsli ohne nüsse")]
    [InlineData("brot ohne milch")]
    [InlineData("nudeln ohne ei")]
    [InlineData("brot ohne gluten")]
    [InlineData("suppe ohne fisch")]
    public void EveryFoodOfTheKnowledgeBase_KeepsItsTraits(string inFront)
    {
        var lost = Matcher.Entries.Select(e => e.Key).Distinct()
            .Select(key => (Key: key, With: Match($"{inFront} mit {key}"), Optional: Match($"{inFront} mit oder ohne {key}")))
            .Where(x => (x.With.Contains & ~(x.Optional.Contains | x.Optional.MayContain)) != FoodTraits.None)
            .Select(x => $"{x.Key}: {x.With.Contains & ~(x.Optional.Contains | x.Optional.MayContain)}");

        Assert.Empty(lost);
    }

    [Theory]
    [InlineData("Reis mit oder ohne Rindfleisch", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Chili mit oder ohne Hackfleisch vom Rind", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Gemüsesuppe mit oder ohne Lamm", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Müsli ohne Nüsse mit oder ohne Mandeln", FoodTraits.TreeNuts | FoodTraits.Almond)]
    [InlineData("Brot ohne Milch mit oder ohne Käse", FoodTraits.Milk)]
    [InlineData("Brot ohne Ei mit oder ohne Mayonnaise", FoodTraits.Egg)]
    [InlineData("Suppe ohne Fleisch mit oder ohne Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Suppe ohne Fleisch mit oder ohne Wurst", FoodTraits.Meat | FoodTraits.Pork | FoodTraits.MammalMeat)]
    [InlineData("Suppe ohne Fisch mit oder ohne Lachs", FoodTraits.Fish)]
    [InlineData("Suppe mit oder ohne Speck und veganen Käse", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Suppe mit oder ohne Markknochen", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Suppe mit oder ohne Knochen", FoodTraits.Meat)]
    public void OptionalFood_DependsOnTheProduct(string line, FoodTraits open)
    {
        var match = Match(line);

        Assert.Equal(FoodTraits.None, match.Contains & open);
        Assert.Equal(open, match.MayContain & open);
    }

    [Theory]
    [InlineData("Müsli ohne Nüsse mit oder ohne Mandeln", TreeNutKinds.All & ~FoodTraits.Almond)]
    [InlineData("Müsli ohne Nüsse mit oder ohne Schokolade", FoodTraits.TreeNuts | TreeNutKinds.All)]
    [InlineData("Reis ohne Milch mit oder ohne Schokolade", FoodTraits.Milk)]
    [InlineData("Chili mit oder ohne Hackfleisch vom Rind", FoodTraits.Pork)]
    public void WhatIsLeftOutOrNamed_StillSettlesTheRest(string line, FoodTraits gone)
    {
        var match = Match(line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }

    /// <summary>Next to a cut, bones only say how it is sold.</summary>
    [Theory]
    [InlineData("Hähnchenbrust mit oder ohne Knochen", "Hähnchenbrust")]
    [InlineData("Putenkeule mit oder ohne Haut und Knochen", "Putenkeule")]
    [InlineData("Kabeljau mit oder ohne Knochen", "Kabeljau")]
    public void Bones_AreNoMeatOfTheirOwn(string line, string cut)
    {
        var (match, plain) = (Match(line), Match(cut));

        Assert.Equal((plain.Contains, plain.MayContain), (match.Contains, match.MayContain));
    }

    [Theory]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, vegan", FoodTraits.Milk)]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan (vegan)", FoodTraits.Milk)]
    [InlineData("suppe mit oder ohne speck", "Suppe mit oder ohne Speck (glutenfrei und vegan)", FoodTraits.Meat | FoodTraits.Pork)]
    public void QualifierBehind_HoldsForTheOptionalFood(string name, string line, FoodTraits gone)
    {
        var match = Matcher.Match(name, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & gone);
    }

    [Theory]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, mit veganem Schinken")]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, vegane Wurst")]
    [InlineData("suppe mit oder ohne parmesan oder tofu", "Suppe mit oder ohne Parmesan oder Tofu, vegan")]
    [InlineData("suppe mit oder ohne parmesan", "Suppe mit oder ohne Parmesan, mit oder ohne Tofu, vegan")]
    public void QualifierOfAnotherFood_LeavesTheOptionalFoodOpen(string name, string line)
    {
        var match = Matcher.Match(name, line);

        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.Milk));
    }

    /// <summary>What a plant substitute behind the optional food may be made of counts as anywhere else.</summary>
    [Fact]
    public void PlantSubstituteBehind_LeavesItsPlantOpen()
    {
        const FoodTraits open = FoodTraits.Soy | FoodTraits.Cashew;

        Assert.Equal(open, Match("Suppe mit oder ohne Lachs, mit veganem Käse").MayContain & open);
        Assert.False(Match("Suppe mit oder ohne Lachs, mit veganem Käse").Contains.HasFlag(FoodTraits.Milk));
    }

    [Fact]
    public void LactoseFreeBehind_HoldsForTheOptionalFood()
    {
        Assert.Equal(LactoseLoad.None, Matcher.Match("suppe mit oder ohne sahne", "Suppe mit oder ohne Sahne, laktosefrei").Lactose);
        Assert.Equal(LactoseLoad.High, Matcher.Match("suppe mit oder ohne sahne", "Suppe mit oder ohne Sahne, laktosefreie Wurst").Lactose);
    }

    /// <summary>The ingest cuts the purpose off the name, so the adding word is the last thing it says.</summary>
    [Theory]
    [InlineData("butter ohne salz plus extra", "Butter ohne Salz plus extra zum Einfetten", "butter ohne salz")]
    [InlineData("butter ohne salz plus etwas", "Butter ohne Salz plus etwas für die Form", "butter ohne salz")]
    [InlineData("butter ohne salz plus 1 el", "Butter ohne Salz plus 1 EL für die Form", "butter ohne salz")]
    [InlineData("butter ohne salz plus 20 g", "Butter ohne Salz plus 20 g zum Einfetten", "butter ohne salz")]
    [InlineData("mehl ohne weizen plus etwas mehr", "Mehl ohne Weizen plus etwas mehr zum Bestäuben", "mehl ohne weizen")]
    [InlineData("zwiebeln ohne schale auf dem brett gehackt", "Zwiebeln ohne Schale auf dem Brett gehackt", "zwiebeln ohne schale")]
    public void MoreOfTheSameFood_ChangesNothing(string name, string line, string plain)
    {
        var (match, expected) = (Matcher.Match(name, line), Match(plain));

        Assert.Equal((expected.Contains, expected.MayContain), (match.Contains, match.MayContain));
        Assert.Equal(Knowledge.LookupProfile(plain, plain), Knowledge.LookupProfile(name, line));
        Assert.Equal(Knowledge.GapOf(plain, plain), Knowledge.GapOf(name, line));
    }

    [Theory]
    [InlineData("Butter ohne Salz plus 1 Ei", FoodTraits.Egg)]
    [InlineData("Butter ohne Salz plus 2 EL Mehl", FoodTraits.Gluten)]
    [InlineData("Butter ohne Salz plus etwas Mehl für die Form", FoodTraits.Gluten)]
    public void AmountOfAnotherFood_AddsIt(string line, FoodTraits added) =>
        Assert.True(Match(line).Contains.HasFlag(added));

    /// <summary>The shape behind an "in" is no second food.</summary>
    [Theory]
    [InlineData("reis in scheiben ohne schale mit reis", "reis")]
    [InlineData("tomaten in stücken ohne haut mit reis", "tomaten")]
    [InlineData("tomaten in feinen würfeln ohne haut mit reis", "tomaten")]
    public void Shape_LeavesTheRatingOfTheFood(string name, string food)
    {
        Assert.Equal(Knowledge.LookupProfile(food)!.Histamine.Class, Knowledge.LookupProfile(name)!.Histamine.Class);
        Assert.False(Knowledge.GapOf(name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    /// <summary>Fish behind or in front of the "ohne" keeps its "buy fresh" mark next to a food of the same class without one.</summary>
    [Fact]
    public void BuyFreshMark_StaysInTheWellToleratedClass()
    {
        string[] fresh = [.. FishAndMeat
            .Where(f => Knowledge.LookupProfile(f)?.Histamine is { Class: ToleranceClass.WellTolerated, FreshnessDependent: true })];

        Assert.True(fresh.Length > 0 || !TestSighi.HasFullList);
        Assert.All(fresh, food =>
        {
            Assert.True(Knowledge.LookupProfile($"{food} ohne salz mit reis")!.Histamine.FreshnessDependent);
            Assert.True(Knowledge.LookupProfile($"reis ohne salz mit {food}")!.Histamine.FreshnessDependent);
        });
    }
}
