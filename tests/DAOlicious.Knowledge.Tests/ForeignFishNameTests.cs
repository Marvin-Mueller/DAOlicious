using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// English and French fish names on imported recipes and scanned labels. The lists know no English or French
/// dishes, so a name with more than cuts and ways of keeping around it must stay unchecked.
/// </summary>
public class ForeignFishNameTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
        """
        [
          { "name": "Frischfisch", "canonical_name": "frischfisch ladenregal", "category": "Fish", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Makrele", "canonical_name": "makrele", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": true },
          { "name": "Hering", "canonical_name": "hering", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": true },
          { "name": "Sardelle", "canonical_name": "sardelle", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": true },
          { "name": "Sardine", "canonical_name": "sardine", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": true },
          { "name": "Forelle", "canonical_name": "forelle", "category": "Fish", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Seelachs", "canonical_name": "seelachs", "category": "Fish", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Tiefgekühlter Fisch", "canonical_name": "tiefgekühlter fisch", "category": "Fish", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Geräucherte Fische", "canonical_name": "geräucherte fische", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gesalzene Fische", "canonical_name": "gesalzene fische", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Getrocknete Fische", "canonical_name": "getrocknete fische", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Fischkonserven", "canonical_name": "fischkonserven", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Fische in Essig", "canonical_name": "fische in essig", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Fischsauce", "canonical_name": "fischsauce", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Brühe", "canonical_name": "brühe", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Butter", "canonical_name": "butter", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Curry", "canonical_name": "curry", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """,
        "[]"));

    [Theory]
    [InlineData("salmon", ToleranceClass.Uncertain)]
    [InlineData("salmon fillets", ToleranceClass.Uncertain)]
    [InlineData("filet de saumon", ToleranceClass.Uncertain)]
    [InlineData("haddock", ToleranceClass.Uncertain)]
    [InlineData("cod", ToleranceClass.Uncertain)]
    [InlineData("fresh fish", ToleranceClass.Uncertain)]
    [InlineData("dover sole", ToleranceClass.Uncertain)]
    [InlineData("trout", ToleranceClass.WellTolerated)]
    [InlineData("rainbow trout fillets", ToleranceClass.WellTolerated)]
    [InlineData("truites", ToleranceClass.WellTolerated)]
    [InlineData("lieu noir", ToleranceClass.WellTolerated)]
    [InlineData("filet de lieu noir", ToleranceClass.WellTolerated)]
    [InlineData("coley", ToleranceClass.WellTolerated)]
    [InlineData("fish fingers", ToleranceClass.WellTolerated)]
    [InlineData("mackerel", ToleranceClass.Avoid)]
    [InlineData("mackerel fillets", ToleranceClass.Avoid)]
    [InlineData("filets de maquereaux", ToleranceClass.Avoid)]
    [InlineData("herring", ToleranceClass.Avoid)]
    [InlineData("harengs", ToleranceClass.Avoid)]
    [InlineData("anchovy", ToleranceClass.Avoid)]
    [InlineData("anchois", ToleranceClass.Avoid)]
    [InlineData("pilchards", ToleranceClass.Avoid)]
    [InlineData("fish sauce", ToleranceClass.Avoid)]
    [InlineData("nuoc mam", ToleranceClass.Avoid)]
    [InlineData("smoked salmon", ToleranceClass.Avoid)]
    [InlineData("hot-smoked trout", ToleranceClass.Avoid)]
    [InlineData("truite fumée", ToleranceClass.Avoid)]
    [InlineData("kippers", ToleranceClass.Avoid)]
    [InlineData("salt cod", ToleranceClass.Avoid)]
    [InlineData("morue", ToleranceClass.Avoid)]
    [InlineData("lox", ToleranceClass.Avoid)]
    [InlineData("stockfish", ToleranceClass.Avoid)]
    [InlineData("caviar", ToleranceClass.Avoid)]
    [InlineData("salmon roe", ToleranceClass.Avoid)]
    public void ForeignName_IsAFishWithItsOwnHistamine(string name, ToleranceClass expected)
    {
        var profile = Kb.LookupProfile(name, $"200 g {name}")!;
        Assert.True(profile.Contains.HasFlag(FoodTraits.Fish));
        Assert.Equal(expected, profile.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(name, $"200 g {name}"));
    }

    /// <summary>The worst class stands whatever else is in the dish; the way it is kept may add mustard or vinegar.</summary>
    [Theory]
    [InlineData("pickled herring")]
    [InlineData("fish stock")]
    [InlineData("canned trout")]
    [InlineData("fumet de poisson")]
    [InlineData("mackerel pie")]
    [InlineData("trout curry")]
    public void ForeignDishToAvoid_StaysToAvoid(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;
        Assert.True(profile.Contains.HasFlag(FoodTraits.Fish));
        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
    }

    [Theory]
    [InlineData("salmon pie")]
    [InlineData("salmon burger")]
    [InlineData("fish cakes")]
    [InlineData("breaded cod")]
    [InlineData("truite panée")]
    [InlineData("soupe de saumon")]
    [InlineData("trout with mustard")]
    [InlineData("creamy trout")]
    [InlineData("vegan salmon")]
    public void ForeignDish_LeavesHistamineAndAllergensOpen(string name) =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(name, name));

    [Theory]
    [InlineData("salmon", "2 salmon fillets, breaded")]
    [InlineData("trout", "1 trout, marinated in mustard")]
    public void WhatTheLineSaysBehindTheName_LeavesItOpen(string name, string line) =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(name, line));

    /// <summary>A known food next to the fish must not answer for it.</summary>
    [Fact]
    public void KnownFoodNextToTheFish_DoesNotRateTheHistamineOfBoth() =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("trout and butter", "trout and butter"));

    /// <summary>The nickel of the can and what the fish lies in are not known, so its allergens must not count as checked.</summary>
    [Theory]
    [InlineData("mackerel", "1 can mackerel")]
    [InlineData("trout", "2 tins of trout")]
    [InlineData("trout", "1 trout, canned")]
    [InlineData("truite", "1 boîte de truite")]
    public void CannedFish_LeavesItsAllergensOpen(string name, string line)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(name, line)!.Histamine.Class);
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf(name, line));
    }

    [Theory]
    [InlineData("salmon", "200 g salmon, smoked", ToleranceClass.Avoid)]
    [InlineData("Lachs", "200 g Lachs (Salmon)", ToleranceClass.Uncertain)]
    [InlineData("Forelle", "1 Forelle (Trout)", ToleranceClass.WellTolerated)]
    [InlineData("cod or haddock fillets", "1 lb cod or haddock fillets", ToleranceClass.Uncertain)]
    [InlineData("trout or salmon", "1 trout or salmon", ToleranceClass.Uncertain)]
    [InlineData("trout", "1 trout (or salmon)", ToleranceClass.Uncertain)]
    [InlineData("trout or mackerel", "1 trout or mackerel", ToleranceClass.Avoid)]
    [InlineData("haddock oder Forelle", "1 haddock oder Forelle", ToleranceClass.Uncertain)]
    public void SeveralNamesInALine_GoByTheStrictestFish(string name, string line, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(name, line)!.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(name, line));
    }

    [Theory]
    [InlineData("2 EL fish sauce")]
    [InlineData("2 tablespoons fish sauce")]
    [InlineData("1 teaspoon fish sauce")]
    [InlineData("50 ml fish sauce")]
    [InlineData("2 cuillères à soupe de fish sauce")]
    [InlineData("1 c. à s. de fish sauce")]
    public void SpoonsAndVolumes_AddNothing(string line) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("fish sauce", line));

    [Theory]
    [InlineData("salmonellen")]
    [InlineData("salmonberries")]
    [InlineData("milkshake")]
    [InlineData("kingfisher")]
    [InlineData("jellyfish")]
    [InlineData("sole")]
    [InlineData("haken")]
    [InlineData("carpaccio")]
    [InlineData("carpe diem")]
    [InlineData("raisin")]
    [InlineData("code")]
    [InlineData("brochettes de poulet")]
    [InlineData("pouletbrochettes")]
    [InlineData("brochettes de boeuf")]
    [InlineData("caviar d'aubergine")]
    [InlineData("caviar d'aubergines")]
    [InlineData("eggplant caviar")]
    [InlineData("citron caviar")]
    [InlineData("caviar de tomates")]
    [InlineData("shellfish")]
    [InlineData("shell fish")]
    public void OtherWord_IsNoFish(string name)
    {
        var match = Matcher.Match(name, $"1 {name}");
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Fish));
    }
}
