using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Everyday names of fresh cuts take the entry of their animal, and what the line says about keeping them still counts.</summary>
public sealed class MeatCutNameTests
{
    // Every entry has a class or category of its own where a test has to tell them apart; made up, not the list's.
    private const string SighiFixture = """
        [
          { "name": "Rindfleisch", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schweinefleisch", "canonical_name": "schweinefleisch frisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Kalbfleisch", "canonical_name": "kalbfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schaffleisch", "canonical_name": "schaffleisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Kotelett", "canonical_name": "kotelette", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Dry aged", "canonical_name": "dry aged fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Geräuchert", "canonical_name": "geräuchertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mariniert", "canonical_name": "mariniertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("tafelspitz", ToleranceClass.WellTolerated)]
    [InlineData("ribeye", ToleranceClass.WellTolerated)]
    [InlineData("rib-eye-steak", ToleranceClass.WellTolerated)]
    [InlineData("rib eye steak", ToleranceClass.WellTolerated)]
    [InlineData("t-bone-steak", ToleranceClass.WellTolerated)]
    [InlineData("flank steak", ToleranceClass.WellTolerated)]
    [InlineData("hüftsteak", ToleranceClass.WellTolerated)]
    [InlineData("rinderlende", ToleranceClass.WellTolerated)]
    [InlineData("rindsnierstück", ToleranceClass.WellTolerated)]
    [InlineData("lammrücken", ToleranceClass.WellTolerated)]
    [InlineData("lammkarrees", ToleranceClass.WellTolerated)]
    [InlineData("kalbskotelett", ToleranceClass.WellTolerated)]
    [InlineData("schweinekotelett", ToleranceClass.Uncertain)]
    [InlineData("schweinskotelett", ToleranceClass.Uncertain)]
    [InlineData("schweine-ribeye", ToleranceClass.Uncertain)]
    [InlineData("schweinelende", ToleranceClass.Uncertain)]
    public void Cut_TakesTheEntryOfItsAnimal(string canonical, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("ribeye", "Ribeye, dry-aged")]
    [InlineData("rib-eye-steak", "Rib-Eye-Steak (28 Tage gereift)")]
    [InlineData("flank steak", "Flank Steak, dry aged")]
    [InlineData("flank steak", "Flank Steak (geräuchert)")]
    [InlineData("tafelspitz", "Tafelspitz, gut abgehangen")]
    [InlineData("rinderlende", "Rinderlende, wet aged")]
    [InlineData("rinderlende", "Rinderlende, trockengereift")]
    [InlineData("rinderlende", "Rinderlende, trocken-gereift")]
    [InlineData("lammrücken", "Lammrücken, geräuchert")]
    [InlineData("schweinekotelett", "Schweinekotelett, mariniert")]
    [InlineData("dry aged ribeye", "Dry Aged Ribeye")]
    [InlineData("dry aged beef", "Dry Aged Beef")]
    [InlineData("trockengereiftes hüftsteak", "trockengereiftes Hüftsteak")]
    public void KeptCut_IsNotRatedAsFresh(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);

    [Theory]
    [InlineData("rinderlende", "Rinderlende, nicht trockengereift")]
    [InlineData("flank steak", "Flank Steak, zimmerwarm")]
    public void CutThatWasNotKept_StaysFresh(string canonical, string raw)
    {
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));
    }

    [Theory]
    [InlineData("steak")]
    [InlineData("beefsteak")]
    [InlineData("tomahawk-steak")]
    [InlineData("corned beef")]
    [InlineData("gestriges ribeye")]
    public void NameThatLeavesAnimalOrKeepingOpen_StaysNotChecked(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));

    [Fact]
    public void Beef_DoesNotHideTheBaconBehindIt() =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile("beef bacon", "Beef Bacon")?.Histamine.Class);
}
