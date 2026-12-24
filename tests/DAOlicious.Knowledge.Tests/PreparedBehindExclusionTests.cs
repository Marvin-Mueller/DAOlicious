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
    [InlineData("Pouletbrust ohne Haut glutenfrei fertig paniert")]
    [InlineData("Pouletbrust ohne Haut gluten- und laktosefrei paniert")]
    [InlineData("Pouletbrust ohne Haut gluten-/laktosefrei paniert")]
    [InlineData("Pouletbrust ohne Haut glutenfrei und laktosefrei paniert")]
    [InlineData("Schnitzel ohne Gluten paniert")]
    [InlineData("Schnitzel ohne Ei und Gluten paniert")]
    public void NoBreadingOrOneWithoutGluten_HoldsNone(string line) =>
        Assert.False(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("Mozzarella ohne Kräuter laktosefrei paniert", LactoseLoad.High)]
    [InlineData("Mozzarella ohne Kräuter laktosefrei mariniert", LactoseLoad.High)]
    [InlineData("Mozzarella ohne Kräuter in laktosefreier Marinade", LactoseLoad.High)]
    [InlineData("Käse ohne Rinde laktosefrei paniert", LactoseLoad.Low)]
    [InlineData("Käseschnitzel ohne Ei laktosefrei paniert", LactoseLoad.Low)]
    [InlineData("Cordon bleu ohne Knochen laktosefrei paniert", LactoseLoad.Low)]
    public void LactoseFreeBreading_LeavesTheCheeseItsLactose(string line, LactoseLoad expected) =>
        Assert.Equal(expected, Matcher.Match(line, line).Lactose);

    [Theory]
    [InlineData("Seitan ohne Soja glutenfrei paniert")]
    [InlineData("Seitan ohne Soja glutenfrei mariniert")]
    [InlineData("Seitan ohne Soja in glutenfreier Marinade")]
    [InlineData("Cordon bleu ohne Schwein glutenfrei mariniert")]
    [InlineData("Fischstäbchen ohne Gräten glutenfrei mariniert")]
    [InlineData("Seitan ohne Gluten paniert")]
    public void GlutenFreeBreadingOrMarinade_LeavesTheFoodItsGluten(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("Pouletbrust ohne Haut glutenfrei mariniert")]
    [InlineData("Pouletbrust ohne Haut in glutenfreier Marinade")]
    [InlineData("Pouletbrust ohne Haut gluten- und laktosefrei mariniert")]
    public void GlutenFreeMarinade_HoldsMustardButNoGluten(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.True(match.MayContain.HasFlag(FoodTraits.Mustard));
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("Sojaschnitzel ohne Zusätze vegan paniert")]
    [InlineData("Sojaschnitzel ohne Zusätze pflanzlich paniert")]
    public void VeganBreading_HoldsGlutenButNoEggOrMilk(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Egg | FoodTraits.Milk));
    }

    [Theory]
    [InlineData("Pouletbrust ohne Haut vegan paniert")]
    [InlineData("Pouletbrust ohne Haut vegan mariniert")]
    public void VeganBreading_LeavesTheMeat(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("Pouletbrust ohne Weizen paniert")]
    [InlineData("Schnitzel ohne Ei und Weizen paniert")]
    public void BreadingWithoutWheat_MayBeSpelt(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.True(match.MayContain.HasFlag(FoodTraits.Gluten));
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Wheat));
    }

    [Theory]
    [InlineData("Salat ohne Speck in Würfeln und Nüsse mariniert")]
    [InlineData("Salat ohne Speck in feinen Streifen und Nüsse mariniert")]
    public void FoodJoinedToAnExcludedCut_StaysLeftOut(string line) =>
        Assert.False(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.TreeNuts));

    [Theory]
    [InlineData("Pouletbrust ohne Haut in Zitronensaft und Sojasauce mariniert")]
    [InlineData("Pouletbrust ohne Haut in Würfeln in Sojasauce mariniert")]
    public void WhatTheFoodIsMarinatedIn_IsInIt(string line) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(FoodTraits.Soy));

    [Theory]
    [InlineData("Pouletbrust ohne Haut in Stücken ohne Knochen mariniert")]
    [InlineData("Pouletbrust ohne Haut in Öl ohne Zucker mariniert")]
    [InlineData("Pouletbrust ohne Haut in Öl ohne Zucker und Salz mariniert")]
    [InlineData("Rindfleisch ohne Knochen in Sojasauce ohne Gluten mariniert")]
    [InlineData("Lachs ohne Haut und Gräten in Sojasauce ohne Weizen mariniert (400 g)")]
    [InlineData("Pouletbrust ohne Haut in Öl statt Butter mariniert")]
    [InlineData("Pouletbrust ohne Haut in Würfeln zum Grillen mariniert")]
    [InlineData("Pouletbrust ohne Haut in Öl ohne Zucker mariniert, 400 g, in feine Streifen geschnitten")]
    public void AsideInsideTheMarinade_LeavesTheMarinade(string line) =>
        Assert.True(Matcher.Match(line, line).MayContain.HasFlag(FoodTraits.Mustard));

    [Theory]
    [InlineData("Pouletbrust ohne Haut in Stücken ohne Marinade")]
    [InlineData("Pouletbrust ohne Haut in Stücken ohne marinierte Haut")]
    public void MarinadeLeftOut_IsNoMarinade(string line) =>
        Assert.False(Matcher.Match(line, line).MayContain.HasFlag(FoodTraits.Mustard));

    [Fact]
    public void AsideInsideTheMarinade_LeavesOutWhatItNames()
    {
        const string soy = "Rindfleisch ohne Knochen in Sojasauce ohne Gluten mariniert";
        const string butter = "Pouletbrust ohne Haut in Öl statt Butter mariniert, mit Nüssen";
        var match = Matcher.Match(soy, soy);

        Assert.True(match.Contains.HasFlag(FoodTraits.Soy));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.False(Matcher.Match(butter, butter).Contains.HasFlag(FoodTraits.Milk));
        Assert.True(Matcher.Match(butter, butter).Contains.HasFlag(FoodTraits.TreeNuts));
    }

    [Theory]
    [InlineData("Pouletbrust ohne Haut senffrei mariniert", FoodTraits.Mustard)]
    [InlineData("Pouletbrust ohne Haut in senffreier Marinade", FoodTraits.Mustard)]
    [InlineData("Pouletbrust ohne Haut sellerie- und senffrei mariniert", FoodTraits.Mustard | FoodTraits.Celery)]
    [InlineData("Pouletbrust ohne Haut fischfrei mariniert", FoodTraits.Fish)]
    [InlineData("Pouletbrust ohne Haut nussfrei paniert", FoodTraits.TreeNuts)]
    [InlineData("Crevetten ohne Haut milchfrei paniert", FoodTraits.Milk)]
    [InlineData("Pouletbrust ohne Haut sesamfrei paniert", FoodTraits.Sesame)]
    [InlineData("Pouletbrust ohne Haut weizenfrei paniert", FoodTraits.Wheat)]
    public void FreeWordOfABreadingOrMarinade_IsNoIngredient(string line, FoodTraits freeOf)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & freeOf);
        Assert.NotEqual(LactoseLoad.High, match.Lactose);
    }

    [Theory]
    [InlineData("Mozzarella ohne Kräuter milchfrei paniert", FoodTraits.Milk)]
    [InlineData("Lachs ohne Haut fischfrei mariniert", FoodTraits.Fish)]
    public void FreeWordOfABreadingOrMarinade_LeavesTheFood(string line, FoodTraits expected) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(expected));

    [Theory]
    [InlineData("weizenfrei")]
    [InlineData("dinkelfrei")]
    public void BreadingFreeOfOneGrain_MayHoldGluten(string free)
    {
        var line = $"Pouletbrust ohne Haut {free} paniert";
        var match = Matcher.Match(line, line);

        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.Gluten));
    }

    [Fact]
    public void NotInMarinade_HoldsNoMustard() =>
        Assert.False(Matcher.Match("Pouletbrust ohne Haut nicht in Marinade", "Pouletbrust ohne Haut nicht in Marinade").MayContain.HasFlag(FoodTraits.Mustard));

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
