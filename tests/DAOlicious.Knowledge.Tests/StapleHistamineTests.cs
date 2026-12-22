using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Everyday staples the SIGHI list rates only under a group entry ("Weizenmehl Type 405" →
/// "Getreide", "Knoblauchzehen" → "Knoblauch", "Rinderhack" → minced meat). The fixture uses the
/// list's group names; the values are made up (the real list is not public).
/// </summary>
public class StapleHistamineTests
{
    private const string SighiFixture = """
        [
          { "name": "Getreide", "canonical_name": "getreide", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Reis", "canonical_name": "reis", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Milch pasteurisiert", "canonical_name": "pasteurisierte milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Geflügelfleisch frisch", "canonical_name": "geflügelfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Rindfleisch frisch", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Hackfleisch vorverpackt", "canonical_name": "hackfleisch vorverpackt", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Pflanzenöl", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tierische Fette", "canonical_name": "tierische fette", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Knoblauch", "canonical_name": "knoblauch", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Lachs", "canonical_name": "lachs", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true }
        ]
        """;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("mehl", "getreide")]
    [InlineData("weizenmehl type 405", "getreide")]
    [InlineData("weizenmehl type 550", "getreide")]
    [InlineData("dinkelmehl typ 630", "getreide")]
    [InlineData("reismehl", "reis")]
    [InlineData("vollkornreismehl", "reis")]
    [InlineData("klebreismehl", "reis")]
    [InlineData("bandnudeln", "teigwaren")]
    [InlineData("mie-nudeln", "teigwaren")]
    [InlineData("spaghetti", "teigwaren")]
    [InlineData("milch", "pasteurisierte milch")]
    [InlineData("laktosefreie milch", "pasteurisierte milch")]
    [InlineData("rindfleisch", "rindfleisch frisch")]
    [InlineData("hähnchenbrustfilet", "geflügelfleisch frisch")]
    [InlineData("hähnchenkeulen", "geflügelfleisch frisch")]
    [InlineData("putenbrust", "geflügelfleisch frisch")]
    [InlineData("rinderbraten", "rindfleisch frisch")]
    [InlineData("schweinehackfleisch", "hackfleisch vorverpackt")]
    [InlineData("rinderhack", "hackfleisch vorverpackt")]
    [InlineData("hackfleisch", "hackfleisch vorverpackt")]
    [InlineData("rapsöl", "pflanzenöl")]
    [InlineData("öl", "pflanzenöl")]
    [InlineData("olivenöl", "pflanzenöl")]
    [InlineData("vollrahm", "sahne")] // one alias table for staples and everyday names
    [InlineData("margarine", "pflanzliche fette")]
    [InlineData("gänseschmalz", "tierische fette")]
    [InlineData("knoblauchzehen", "knoblauch")]
    [InlineData("knoblauchknolle", "knoblauch")]
    public void Staple_ResolvesToTheGroupEntry(string canonical, string expectedKey) =>
        Assert.Equal(expectedKey, Sighi.StapleKey(canonical));

    [Theory]
    [InlineData("buchweizenmehl")] // buckwheat is no grain entry here
    [InlineData("kichererbsenmehl")]
    [InlineData("glasnudeln")] // mung bean starch, not wheat pasta
    [InlineData("reisnudeln")]
    [InlineData("walnussöl")] // nut oils differ (own entry)
    [InlineData("sesamöl")] // seed oils other than rapeseed and sunflower stay open
    [InlineData("fett")] // plant or animal: unknown
    [InlineData("putenschinken")] // processed meat, not fresh
    [InlineData("hühnerbrühe")]
    [InlineData("rinderbrühe")]
    [InlineData("lachsfilet")] // fish goes by the fish
    [InlineData("entenleber")] // offal, no cut of fresh duck
    [InlineData("knoblauchöl")]
    [InlineData("parmesanrinde")]
    [InlineData("lachs und hähnchenbrust")]
    public void NotCoveredByAGroupEntry_StaysOpen(string canonical) =>
        Assert.Null(Sighi.StapleKey(canonical));

    [Fact]
    public void FreshMeat_KeepsTheFreshnessFlag()
    {
        var histamine = Kb.LookupProfile("hähnchenbrustfilet", "1 Hähnchenbrustfilet")?.Histamine;

        Assert.NotNull(histamine);
        Assert.Equal(ToleranceClass.WellTolerated, histamine.Class);
        Assert.True(histamine.FreshnessDependent);
    }

    [Fact]
    public void Mince_TakesTheMincedMeatEntry()
    {
        var histamine = Kb.LookupProfile("schweinehackfleisch", "250 g Schweinehackfleisch")?.Histamine;

        Assert.Equal(ToleranceClass.Uncertain, histamine?.Class);
    }

    [Fact]
    public void FishFillet_StillGoesByTheFish()
    {
        var histamine = Kb.LookupProfile("lachsfilet", "200 g Lachsfilet")?.Histamine;

        Assert.Equal(ToleranceClass.Avoid, histamine?.Class);
    }

    [Theory]
    [InlineData("weizenmehl type 405", "500 g Weizenmehl Type 405")]
    [InlineData("knoblauchzehen", "3 Knoblauchzehen")]
    [InlineData("hähnchenbrust", "300 g Hähnchenbrust")]
    [InlineData("milch", "500 ml Milch")]
    [InlineData("bandnudeln", "300 g Bandnudeln")]
    [InlineData("rapsöl", "1 EL Rapsöl")]
    public void Staple_IsNoHistamineGap(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Fact]
    public void WithoutTheGroupEntry_TheStapleStaysAGap()
    {
        // Only where the list itself has the group entry: the demo list has no "Getreide".
        var demo = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

        Assert.Equal(KnowledgeGap.Histamine, demo.GapOf("weizenmehl", "Weizenmehl"));
    }
}
