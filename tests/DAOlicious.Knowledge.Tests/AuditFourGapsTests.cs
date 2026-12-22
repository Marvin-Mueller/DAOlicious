using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Names of the fourth accuracy audit (docs/knowledge-base/accuracy-audits.md, sources.md GAP): each
/// one takes the histamine rating of the list entry whose wording covers it, new foods state their
/// allergens, and what no entry covers stays a gap on purpose. A fixture with only the target
/// entries keeps the test independent of the full list.
/// </summary>
public class AuditFourGapsTests
{
    private const string TargetFixture = """
        [
          { "name": "Rindfleisch frisch", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Schweinefleisch frisch", "canonical_name": "schweinefleisch frisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Kalbfleisch", "canonical_name": "kalbfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Ente", "canonical_name": "ente", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Entrecôte", "canonical_name": "entrecôte", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Salami", "canonical_name": "salami", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Eiweiß", "canonical_name": "eiweiß", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Schokolade", "canonical_name": "schokolade", "category": "Other", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Haferflocken", "canonical_name": "haferflocken", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Getreide", "canonical_name": "getreide", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Reis", "canonical_name": "reis", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mozzarella", "canonical_name": "mozzarella", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Bouillon", "canonical_name": "bouillon", "category": "Other", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Apfel", "canonical_name": "apfel", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Himbeere", "canonical_name": "himbeere", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Kürbis", "canonical_name": "kürbis", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Ingwer", "canonical_name": "ingwer", "category": "Spices", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tierische Fette", "canonical_name": "tierische fette", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(TargetFixture, "[]"));

    [Theory]
    [InlineData("rindshuft", ToleranceClass.WellTolerated)]
    [InlineData("rindshüfte", ToleranceClass.WellTolerated)]
    [InlineData("entrecôtes doubles", ToleranceClass.WellTolerated)]
    [InlineData("schweinsbrust", ToleranceClass.Uncertain)]
    [InlineData("kalbsbrust", ToleranceClass.WellTolerated)]
    [InlineData("entenbrüstli", ToleranceClass.WellTolerated)]
    [InlineData("salamischeiben", ToleranceClass.Avoid)]
    [InlineData("schokoladen-würfeli", ToleranceClass.Avoid)]
    [InlineData("schokowürfeli", ToleranceClass.Avoid)]
    [InlineData("feine haferflöckli", ToleranceClass.WellTolerated)]
    [InlineData("frisches eiweiss", ToleranceClass.Uncertain)]
    [InlineData("hühnerbouillon-pulver", ToleranceClass.Avoid)]
    [InlineData("burrata", ToleranceClass.WellTolerated)]
    [InlineData("naturtrüber apfelsaft", ToleranceClass.WellTolerated)]
    [InlineData("riso venere", ToleranceClass.WellTolerated)]
    [InlineData("teffmehl", ToleranceClass.WellTolerated)]
    [InlineData("kürbispüree", ToleranceClass.WellTolerated)]
    [InlineData("tiefgekühlte beerenmischung", ToleranceClass.Avoid)]
    [InlineData("ginger beer", ToleranceClass.Uncertain)]
    [InlineData("bratcrème", ToleranceClass.WellTolerated)]
    public void AuditName_TakesTheClassOfTheEntryThatCoversIt(string canonical, ToleranceClass expected)
    {
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
    }

    [Theory]
    [InlineData("erdnussöl")]
    [InlineData("sesamöl")]
    [InlineData("glace")]
    [InlineData("gelato fior di latte")]
    [InlineData("shirataki")]
    [InlineData("shirataki-nudeln")]
    [InlineData("shiratakinudeln")]
    [InlineData("konjak-spaghetti")]
    [InlineData("konjac-nudeln")]
    [InlineData("konjacmehl")]
    [InlineData("sauerteigextrakt")]
    [InlineData("zuckeraugen")]
    public void NoListEntryCoversIt_StaysAHistamineGap(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));

    /// <summary>Some mixes hold spinach and rocket, both to be avoided: a lettuce rating would be too kind.</summary>
    [Fact]
    public void BabyLeafSalad_StaysUnknown() =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("jungsalat", "jungsalat"));

    [Theory]
    [InlineData("räucherchips")]
    [InlineData("räucherspäne")]
    public void WoodForSmoking_IsNoFood(string canonical) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));

    /// <summary>A cut that starts with "s" may follow the animal with one "s" or two; made-up classes.</summary>
    private static readonly KnowledgeBase Cuts = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
        """
        [
          { "name": "Schweinefleisch frisch", "canonical_name": "schweinefleisch frisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": true },
          { "name": "Rindfleisch frisch", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": true },
          { "name": "Kalbfleisch", "canonical_name": "kalbfleisch frisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schnitzel", "canonical_name": "schnitzel", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true }
        ]
        """, "[]"));

    [Theory]
    [InlineData("schweinschnitzel")]
    [InlineData("schweinsschnitzel")]
    [InlineData("schweineschnitzel")]
    [InlineData("schweinsteak")]
    [InlineData("schweinsteaks")]
    [InlineData("schweinschenkel")]
    [InlineData("rindschnitzel")]
    [InlineData("rindsteak")]
    [InlineData("rindssteak")]
    [InlineData("rindsteaks")]
    [InlineData("rindschenkel")]
    [InlineData("kalbsteak")]
    [InlineData("kalbssteak")]
    [InlineData("kalbschnitzel")]
    public void CutWithOneOrTwoS_TakesTheAnimalNotTheGeneralCut(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Cuts.LookupProfile(canonical, canonical)?.Histamine.Class);

    /// <summary>The ending joins only by a hyphen, and only to the word right before it.</summary>
    [Fact]
    public void PowderAsAWordOfItsOwn_NamesNoFood() =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("weisses pulver", "weisses pulver"));

    [Fact]
    public void LinkingWordRightBeforeTheEnding_IsNoFoodEither() =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("tee mit-pulver", "tee mit-pulver"));

    /// <summary>
    /// The classes are made up for the test: what counts is that the powder has a stricter entry
    /// than its food, and that neither a hyphen nor an adjective brings back the milder one.
    /// </summary>
    private static readonly KnowledgeBase Powders = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
        """
        [
          { "name": "Milch", "canonical_name": "milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Milchpulver", "canonical_name": "milchpulver", "category": "Dairy", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Paprika", "canonical_name": "paprika", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "scharfes Paprikapulver", "canonical_name": "scharfes paprikapulver", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Butter", "canonical_name": "butter", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Erdnuss", "canonical_name": "erdnuss", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sahne", "canonical_name": "sahne", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "saure Sahne", "canonical_name": "saure sahne", "category": "Dairy", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sojamilch", "canonical_name": "sojamilch", "category": "Dairy", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Brühe", "canonical_name": "brühe", "category": "Other", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Himbeere", "canonical_name": "himbeere", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Erdbeere", "canonical_name": "erdbeere", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Minze", "canonical_name": "minze", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kakaopulver", "canonical_name": "kakaopulver", "category": "Other", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tomatenwürfel", "canonical_name": "tomatenwürfel", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zwiebel", "canonical_name": "zwiebel", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Vanille", "canonical_name": "vanille", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pilze", "canonical_name": "pilze", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Ente", "canonical_name": "ente", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """, "[]"));

    /// <summary>Only a plant word before a dairy entry makes another food of it; every other word keeps the rating.</summary>
    [Theory]
    [InlineData("vegane brühwürfel")]
    [InlineData("veganes brühpulver")]
    [InlineData("veganes kakaopulver")]
    [InlineData("vanille-kakaopulver")]
    [InlineData("zwiebel-tomatenwürfel")]
    [InlineData("vegane tomatenwürfel")]
    [InlineData("geräuchertes pilzpulver")]
    [InlineData("vegane pilzpaste")]
    [InlineData("vanille-milchpulver")]
    [InlineData("tomate mit milchpulver")]
    [InlineData("haferkekse mit milchpulver")]
    public void WordInFrontOfAPowder_NeverTakesItsRatingAway(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Powders.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("milchpulver")]
    [InlineData("milch-pulver")]
    [InlineData("feines milchpulver")]
    [InlineData("feines milch-pulver")]
    [InlineData("scharfes paprikapulver")]
    [InlineData("scharfes paprika-pulver")]
    [InlineData("laktosefreies milchpulver")]
    public void PowderWithAnEntryOfItsOwn_NeverTakesTheMilderFood(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Powders.LookupProfile(canonical, canonical)?.Histamine.Class);

    /// <summary>The whole food decides, not the milder word at its end ("Butter", "Sahne").</summary>
    [Theory]
    [InlineData("erdnussbutter-pulver")]
    [InlineData("erdnussbutterpulver")]
    [InlineData("saure sahne-pulver")]
    [InlineData("saure sahnepulver")]
    [InlineData("soja-sahne-pulver")]
    [InlineData("sojasahnepulver")]
    [InlineData("gemüsebrühwürfel")]
    [InlineData("gemüsebrüh-würfel")]
    [InlineData("himbeerpulver")]
    [InlineData("himbeer-pulver")]
    [InlineData("gefriergetrocknetes himbeerpulver")]
    [InlineData("erdbeerpulver")]
    [InlineData("erdbeerkonzentrat")]
    [InlineData("walderdbeerpulver")]
    [InlineData("minzpaste")]
    public void PowderWithoutAnEntry_IsRatedLikeItsWholeFood(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Powders.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("soja milch-pulver")]
    [InlineData("reis-milch-pulver")]
    [InlineData("mandel-milch-pulver")]
    [InlineData("soja milchpulver")]
    [InlineData("veganes milchpulver")]
    public void PlantMilkPowder_IsNoDairyMilk(string canonical) =>
        Assert.True(Powders.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);

    /// <summary>The "e" is only put back for a food of its own: "Pimente" would end in "Ente".</summary>
    [Fact]
    public void AllspicePowder_IsNoDuck() =>
        Assert.True(Powders.GapOf("pimentpulver", "pimentpulver") is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
}
