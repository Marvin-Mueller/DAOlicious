using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Everyday names of fresh cuts take the entry of their animal, and what the line says about keeping them still counts.</summary>
public sealed class MeatCutNameTests
{
    /// <summary>Made-up classes, only different where a test has to tell the entries apart.</summary>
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
    [InlineData("t-bone steak", ToleranceClass.WellTolerated)]
    [InlineData("frisches rib-eye steak", ToleranceClass.WellTolerated)]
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
    [InlineData("t-bone steak", "T-Bone Steak, dry aged")]
    [InlineData("t-bone steak", "T-Bone Steak (geräuchert)")]
    [InlineData("dry aged t-bone steak", "Dry Aged T-Bone Steak")]
    [InlineData("rib-eye steak", "Rib-Eye Steak, mariniert")]
    [InlineData("rib-eye steak", "Rib-Eye Steak (dry aged)")]
    [InlineData("dry aged rib-eye steak", "Dry Aged Rib-Eye Steak")]
    [InlineData("flat-iron steak", "Flat-Iron Steak, 28 Tage gereift")]
    [InlineData("flat-iron steak", "Flat-Iron Steak (mariniert)")]
    [InlineData("geräuchertes flat-iron steak", "geräuchertes Flat-Iron Steak")]
    [InlineData("hüftsteak vom schwein", "Hüftsteak vom Schwein, dry aged")]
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

    [Theory]
    [InlineData("hüftsteak vom schwein", ToleranceClass.Uncertain)]
    [InlineData("tafelspitz vom schwein", ToleranceClass.Uncertain)]
    [InlineData("ribeye-steak vom schwein", ToleranceClass.Uncertain)]
    [InlineData("flank steak vom schwein", ToleranceClass.Uncertain)]
    [InlineData("hüftsteak vom lamm", ToleranceClass.WellTolerated)]
    [InlineData("hüftsteak vom rind", ToleranceClass.WellTolerated)]
    public void AnimalBehindTheCut_DecidesTheRating(string canonical, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("hüftsteak", "Hüftsteak (Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak, vom Schwein")]
    [InlineData("hüftsteak", "Hüftsteak (Lamm)")]
    [InlineData("hüftsteak", "Hüftsteak (Schweinehüfte)")]
    [InlineData("flank steak", "Flank Steak, Schwein")]
    [InlineData("flank steak", "Flank Steak (pork)")]
    [InlineData("t-bone-steak", "T-Bone-Steak (Schwein)")]
    [InlineData("rumpsteak", "Rumpsteak (Schwein)")]
    [InlineData("flank steak", "Flank Steak, Rind, dry aged")]
    [InlineData("rumpsteak", "Rumpsteak, Rind, dry aged")]
    [InlineData("schweinerücken", "Schweinerücken (Kasseler)")]
    [InlineData("schweinenacken", "Schweinenacken (Kasseler)")]
    [InlineData("schweinekotelett", "Schweinekotelett (Rippli)")]
    [InlineData("schweinelende", "Schweinelende (Lachsschinken)")]
    [InlineData("rinderschulter", "Rinderschulter (Sauerbraten)")]
    public void LineThatNamesAnotherMeatOrProduct_StaysNotChecked(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("hüftsteak", "Hüftsteak (Rind)")]
    [InlineData("tafelspitz", "Tafelspitz (Rindfleisch)")]
    [InlineData("rinderschulter", "Rinderschulter (Schmorbraten)")]
    [InlineData("rinderschulter", "Rinderschulter (für Sauerbraten)")]
    [InlineData("schweinelende", "Schweinelende (Schweinefilet)")]
    public void BracketThatRepeatsTheMeat_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("beef bacon", "Beef Bacon")]
    [InlineData("ribeye bacon", "Ribeye Bacon")]
    [InlineData("ribeye-bacon", "Ribeye-Bacon")]
    [InlineData("tafelspitz bacon", "Tafelspitz Bacon")]
    public void Beef_DoesNotHideTheBaconBehindIt(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
}
