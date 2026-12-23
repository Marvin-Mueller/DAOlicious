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
    [InlineData("haddock fillets", ToleranceClass.Uncertain)]
    [InlineData("fresh haddock", ToleranceClass.Uncertain)]
    [InlineData("fresh codfish", ToleranceClass.Uncertain)]
    [InlineData("strips of salmon", ToleranceClass.Uncertain)]
    [InlineData("fresh haddock fillets", ToleranceClass.Uncertain)]
    [InlineData("fillet of haddock", ToleranceClass.Uncertain)]
    [InlineData("cod", ToleranceClass.Uncertain)]
    [InlineData("fresh fish", ToleranceClass.Uncertain)]
    [InlineData("dover sole", ToleranceClass.Uncertain)]
    [InlineData("fillet of sole", ToleranceClass.Uncertain)]
    [InlineData("fillets of sole", ToleranceClass.Uncertain)]
    [InlineData("sole fillets", ToleranceClass.Uncertain)]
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
    [InlineData("anchovies", ToleranceClass.Avoid)]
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
    [InlineData("saltfish", ToleranceClass.Avoid)]
    [InlineData("codfish", ToleranceClass.Avoid)]
    [InlineData("haddock", ToleranceClass.Avoid)]
    [InlineData("filet de haddock", ToleranceClass.Avoid)]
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
    [InlineData("turbot stock")]
    [InlineData("fish head stock")]
    [InlineData("canned trout")]
    [InlineData("fumet de poisson")]
    [InlineData("mackerel pie")]
    [InlineData("anchovies pie")]
    [InlineData("anchovies, breaded")]
    [InlineData("trout curry")]
    public void ForeignDishToAvoid_StaysToAvoid(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;
        Assert.True(profile.Contains.HasFlag(FoodTraits.Fish));
        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
    }

    [Theory]
    [InlineData("anchovies pie")]
    [InlineData("anchovies, breaded")]
    public void ForeignDishToAvoid_LeavesItsAllergensOpen(string name) =>
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf(name, name));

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
    [InlineData("fish cutlets")]
    [InlineData("fish strips")]
    [InlineData("cod strips")]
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
    [InlineData("haddock oder Forelle", "1 haddock oder Forelle", ToleranceClass.Avoid)]
    [InlineData("haddock", "300 g de haddock", ToleranceClass.Avoid)]
    [InlineData("cod", "1 lb cod (or haddock fillets)", ToleranceClass.Uncertain)]
    [InlineData("Schellfisch", "200 g Schellfisch (Haddock)", ToleranceClass.Uncertain)]
    [InlineData("salmon", "400 g salmon, cut into thin strips", ToleranceClass.Uncertain)]
    public void SeveralNamesInALine_GoByTheStrictestFish(string name, string line, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(name, line)!.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(name, line));
    }

    /// <summary>Recipe lines use the words for kept fish for everything around it, too: the fish is still fresh.</summary>
    [Theory]
    [InlineData("salmon fillets", "4 salmon fillets, salt and pepper to taste", KnowledgeGap.Unknown)]
    [InlineData("salmon fillets", "4 salmon fillets (salt to taste)", KnowledgeGap.None)]
    [InlineData("salmon", "400 g salmon, cooked in salted water", KnowledgeGap.Unknown)]
    [InlineData("salmon", "2 salmon, salted to taste", KnowledgeGap.None)]
    [InlineData("salmon", "500 g salmon, can be frozen", KnowledgeGap.Unknown)]
    [InlineData("trout fillets", "2 trout fillets (you can use salmon)", KnowledgeGap.Unknown)]
    [InlineData("trout fillets", "2 trout fillets (you can cut the salmon)", KnowledgeGap.Unknown)]
    [InlineData("trout", "2 trout, rinsed and dried", KnowledgeGap.Unknown)]
    [InlineData("trout", "2 trout, cleaned and dried", KnowledgeGap.None)]
    [InlineData("trout", "2 whole trout, cleaned, dried", KnowledgeGap.None)]
    [InlineData("trout", "2 trout, rinsed, dried", KnowledgeGap.Unknown)]
    [InlineData("trout", "2 trout, smoked salt", KnowledgeGap.None)]
    [InlineData("trout", "2 trout, smoked sea salt", KnowledgeGap.None)]
    [InlineData("trout", "salt the trout", KnowledgeGap.None)]
    [InlineData("salmon", "400 g salmon (in stock)", KnowledgeGap.Unknown)]
    [InlineData("trout", "2 trout, with smoked paprika", KnowledgeGap.Histamine)]
    [InlineData("trout with smoked paprika", "2 trout with smoked paprika", KnowledgeGap.Histamine)]
    [InlineData("salmon and smoked paprika", "salmon and smoked paprika", KnowledgeGap.Histamine)]
    [InlineData("salmon with salted butter", "salmon with salted butter", KnowledgeGap.Histamine)]
    [InlineData("salmon", "salmon (not smoked)", KnowledgeGap.Unknown)]
    [InlineData("not smoked salmon", "200 g not smoked salmon", KnowledgeGap.Unknown)]
    [InlineData("salmon", "200 g salmon (on sale)", KnowledgeGap.None)]
    [InlineData("saumon et œufs", "saumon et œufs", KnowledgeGap.Unknown)]
    public void WhatTheCookDoes_DoesNotKeepTheFish(string name, string line, KnowledgeGap expected)
    {
        Assert.NotEqual(ToleranceClass.Avoid, Kb.LookupProfile(name, line)!.Histamine.Class);
        Assert.Equal(expected, Kb.GapOf(name, line));
    }

    [Theory]
    [InlineData("salmon", "200 g salmon (hot smoked)")]
    [InlineData("trout", "2 trout, salted")]
    [InlineData("smoked king salmon", "200 g smoked king salmon")]
    [InlineData("small can salmon", "1 small can salmon")]
    [InlineData("can pink salmon", "1 can pink salmon")]
    [InlineData("salmon", "salmon, 1 can")]
    [InlineData("dried cod", "100 g dried cod")]
    [InlineData("cod", "100 g cod, dried")]
    [InlineData("cod", "cod, cleaned, dried cod")]
    [InlineData("smoked salt cod", "100 g smoked salt cod")]
    [InlineData("smoked salt Atlantic cod", "100 g smoked salt Atlantic cod")]
    [InlineData("dried salt Pacific cod", "100 g dried salt Pacific cod")]
    [InlineData("salt Atlantic cod", "200 g salt Atlantic cod")]
    [InlineData("cod", "200 g cod, gutted, dried")]
    [InlineData("cod", "200 g cod, gutted and dried")]
    [InlineData("salmon", "400 g salmon, cut into strips and smoked")]
    [InlineData("salt sea bass", "200 g salt sea bass")]
    [InlineData("saumon salé", "200 g saumon salé")]
    [InlineData("truite fumée et citron", "truite fumée et citron")]
    [InlineData("trout in vinegar", "trout in vinegar")]
    [InlineData("smoked Lachs", "200 g smoked Lachs")]
    [InlineData("œufs de saumon", "50 g œufs de saumon")]
    public void KeptFish_IsToAvoid(string name, string line) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(name, line)!.Histamine.Class);

    [Fact]
    public void FishOnAStick_IsNoStock() =>
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile("Forelle am Stock", "2 Forelle am Stock")!.Histamine.Class);

    [Theory]
    [InlineData("caviar", true)]
    [InlineData("caviar butter", true)]
    [InlineData("caviar pasta", true)]
    [InlineData("balsamic caviar butter", false)]
    [InlineData("caviar de betterave au beurre", false)]
    [InlineData("black caviar", true)]
    [InlineData("can caviar", true)]
    [InlineData("salmon caviar", true)]
    [InlineData("caviar d'esturgeon", true)]
    [InlineData("blinis with caviar", true)]
    [InlineData("blinis au caviar", true)]
    [InlineData("caviar, to serve", true)]
    [InlineData("balsamic caviar", false)]
    [InlineData("Balsamico-Caviar", false)]
    [InlineData("caviar de légumes", false)]
    [InlineData("caviar de betterave", false)]
    [InlineData("caviar de lentilles", false)]
    [InlineData("seaweed caviar", false)]
    [InlineData("cowboy caviar", false)]
    [InlineData("caviar lime", false)]
    [InlineData("vegan caviar", false)]
    public void Caviar_IsFishOnlyAsRoe(string name, bool isFish)
    {
        var profile = Kb.LookupProfile(name, $"50 g {name}");
        Assert.Equal(isFish, profile?.Contains.HasFlag(FoodTraits.Fish) == true);
        Assert.Equal(isFish, profile?.Histamine.Class == ToleranceClass.Avoid);
        Assert.True(isFish || Kb.GapOf(name, $"50 g {name}") != KnowledgeGap.None);
    }

    [Theory]
    [InlineData("fish seasoning", FoodTraits.Fish)]
    [InlineData("salmon rub", FoodTraits.Fish)]
    [InlineData("Trout-Spices", FoodTraits.Fish)]
    [InlineData("épices pour poisson", FoodTraits.Fish)]
    [InlineData("eel sauce", FoodTraits.Fish)]
    public void ProductWithoutTheAllergen_DoesNotContainIt(string name, FoodTraits missing) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(name, $"200 g {name}").Contains & missing);

    [Theory]
    [InlineData("trout rubbed with butter")]
    [InlineData("fish spiced with cumin")]
    [InlineData("salmon, rub with butter")]
    [InlineData("salmon spice crusted with butter")]
    [InlineData("salmon rub-roasted with butter")]
    [InlineData("cod spice rub crusted with butter")]
    public void SeasonedFish_IsStillFish(string name)
    {
        Assert.True(Matcher.Match(name, name).Contains.HasFlag(FoodTraits.Fish));
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(name, name));
    }

    /// <summary>English and French free-from words are often an offer, not the food; they clear nothing.</summary>
    [Theory]
    [InlineData("spaghetti", "400 g spaghetti (or gluten-free)", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("pasta", "200 g pasta (or gluten-free pasta)", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Nudeln", "200 g Nudeln (ou sans gluten)", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Couscous", "200 g Couscous (or quinoa for gluten-free)", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("seitan", "200 g seitan (not gluten free)", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("tuna", "1 can tuna (or a vegetarian alternative)", FoodTraits.Fish)]
    [InlineData("bacon", "100 g bacon (or vegetarian alternative)", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("parmesan", "50 g parmesan (not suitable for vegetarians)", FoodTraits.AnimalRennet)]
    [InlineData("Lachs without bones and prawns", "500 g Lachs without bones and prawns", FoodTraits.Fish | FoodTraits.Crustaceans)]
    public void OfferedAlternative_KeepsTheAllergensOfTheFood(string name, string line, FoodTraits kept) =>
        Assert.Equal(kept, Matcher.Match(name, line).Contains & kept);

    [Fact]
    public void EelSauce_IsTheGlazeOfUnagiSauce()
    {
        var (eel, unagi) = (Matcher.Match("eel sauce"), Matcher.Match("unagi sauce"));
        Assert.Equal((unagi.Contains, unagi.MayContain), (eel.Contains, eel.MayContain));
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
