using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Names of the accuracy audit of 2026-12-10 (docs/knowledge-base/accuracy-audits.md): each one
/// takes the histamine rating of the list entry whose wording covers it, or is at least checked
/// for allergens. A fixture with only the target entries keeps the test independent of the full list.
/// </summary>
public class AuditTwoNamesTests
{
    private const string TargetFixture = """
        [
          { "name": "Salami", "canonical_name": "salami", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Geräuchertes Fleisch", "canonical_name": "geräuchertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Frischkäse", "canonical_name": "frischkäse", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Weichkäse (gereift)", "canonical_name": "weichkäse gereift", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Sojaprodukte (Tofu etc.)", "canonical_name": "sojaprodukte", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Zitrusfrüchte", "canonical_name": "zitrusfrucht", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Nori-Algen", "canonical_name": "nori-algen", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Koriander", "canonical_name": "gewürzkoriander", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Fenchel", "canonical_name": "fenchel", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kardamom", "canonical_name": "kardamom", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gewürznelken", "canonical_name": "gewürznelken", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Meerrettich", "canonical_name": "meerrettich", "category": "VegetablesMushrooms", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Scharfe Gewürze", "canonical_name": "scharfe gewürze", "category": "Spices", "class": "Avoid", "mechanisms": ["GutPermeability"], "freshness_dependent": false },
          { "name": "Birnen", "canonical_name": "birne", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Karotte", "canonical_name": "karotte", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Eiweiss", "canonical_name": "eiweiß", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Küchenkräuter", "canonical_name": "küchenkräuter", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(TargetFixture, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("salsiz", "salami")]
    [InlineData("rippli", "geräuchertes fleisch")]
    [InlineData("geräuchertes rippli", "geräuchertes fleisch")]
    [InlineData("paneer", "frischkäse")]
    [InlineData("weichkäse", "weichkäse gereift")]
    [InlineData("helle misopaste", "sojaprodukte")]
    [InlineData("kumquats", "zitrusfrucht")]
    [InlineData("orangeat", "zitrusfrucht")]
    [InlineData("zitronat", "zitrusfrucht")]
    [InlineData("noriblätter", "nori-algen")]
    [InlineData("nori-blätter", "nori-algen")]
    [InlineData("koriandersamen", "gewürzkoriander")]
    [InlineData("fenchelsamen", "fenchel")]
    [InlineData("kardamomkapseln", "kardamom")]
    [InlineData("gewürznelke", "gewürznelken")]
    [InlineData("wasabipaste", "meerrettich")]
    [InlineData("garam masala", "scharfe gewürze")]
    [InlineData("birnensaft", "birne")]
    [InlineData("rüeblisaft", "karotte")]
    [InlineData("eiweisse", "eiweiß")]
    [InlineData("kistchen kresse", "küchenkräuter")]
    public void AuditName_TakesTheListEntryThatCoversIt(string canonical, string key)
    {
        Assert.Equal(key, Sighi.CommonNameKey(canonical));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("zitronengras")]
    [InlineData("zitronengrasstängel")]
    [InlineData("safran")]
    [InlineData("kapern")]
    [InlineData("passionsfrüchte")]
    [InlineData("maracuja")]
    public void CheckedForAllergens_ButNotOnTheHistamineList_IsAHistamineGap(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));

    [Fact]
    public void FleurDeSel_IsNeutral() =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("fleur de sel", "1 Prise Fleur de Sel"));

    [Fact]
    public void Salsiz_IsMeatAndMaybePork()
    {
        var profile = Kb.LookupProfile("salsiz", "1 Salsiz");

        Assert.Equal(ToleranceClass.Avoid, profile?.Histamine.Class);
        Assert.True(profile?.Contains.HasFlag(FoodTraits.Meat));
        Assert.True(profile?.MayContain.HasFlag(FoodTraits.Pork));
    }
}
