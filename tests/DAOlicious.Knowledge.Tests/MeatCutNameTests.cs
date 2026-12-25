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
          { "name": "Geflügel", "canonical_name": "geflügelfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Kotelett", "canonical_name": "kotelette", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Dry aged", "canonical_name": "dry aged fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Geräuchert", "canonical_name": "geräuchertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mariniert", "canonical_name": "mariniertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Konserve", "canonical_name": "fleischkonserven", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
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
    [InlineData("t-bone steak", "1 Dose T-Bone Steak")]
    [InlineData("dose kotelett", "1 dose kotelett, abgetropft")]
    [InlineData("t\u2011bone steak", "T\u2011Bone Steak, dry aged")]
    [InlineData("t\u2011bone steak", "T\u2011Bone Steak (geräuchert)")]
    [InlineData("rib\u2011eye", "Rib\u2011Eye, dry aged")]
    [InlineData("t\u2013bone steak", "T\u2013Bone Steak (mariniert)")]
    [InlineData("rinder\u2011steak", "Rinder\u2011Steak, dry aged")]
    [InlineData("bio\u2011rindersteak", "Bio\u2011Rindersteak, dry aged")]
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
    [InlineData("t\u2011bone steak", "T\u2011Bone Steak (Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak (Rind oder Schwein)")]
    [InlineData("hüftsteak", "Hüftsteak, 200 g (Schweinehüfte)")]
    [InlineData("hüftsteak", "Hüftsteak (vom Strauß)")]
    [InlineData("hüftsteak", "Hüftsteak (Straußenfleisch)")]
    [InlineData("hüftsteak", "Hüftsteak (Elch)")]
    [InlineData("hüftsteak", "Hüftsteak (Kitz)")]
    [InlineData("flank steak", "Flank Steak (turkey)")]
    [InlineData("hüftsteak", "Hüftsteak, Schwein, Lamm")]
    [InlineData("hüftsteak", "Hüftsteak (Lachsschinken)")]
    [InlineData("schweinerücken", "Schweinerücken (Kasseler mit Knochen)")]
    [InlineData("schweinekotelett ohne knochen", "Schweinekotelett ohne Knochen (Kasseler)")]
    [InlineData("schweinekotelett mit knochen", "Schweinekotelett mit Knochen (Kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken, geschnitten (Kasseler)")]
    [InlineData("schweinerücken", "Schweinerücken, z.B. Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken, am besten Kasseler")]
    [InlineData("schweinerücken", "Schweinerücken (frisch oder Kasseler)")]
    [InlineData("schweinenacken", "Schweinenacken (Kasseler, mit Schwarte)")]
    public void LineThatNamesAnotherMeatOrProduct_StaysNotChecked(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("hüftsteak", "Hüftsteak (Rind)")]
    [InlineData("tafelspitz", "Tafelspitz (Rindfleisch)")]
    [InlineData("rinderschulter", "Rinderschulter (Schmorbraten)")]
    [InlineData("rinderschulter", "Rinderschulter (Räucherspeck)")]
    [InlineData("rinderschulter", "Rinderschulter (für Sauerbraten)")]
    [InlineData("schweinelende", "Schweinelende (Schweinefilet)")]
    public void BracketThatRepeatsTheMeat_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    /// <summary>A part of the animal, a food next to the cut or one that is ruled out does not contradict it.</summary>
    [Theory]
    [InlineData("hähnchenfleisch", "Hähnchenfleisch (Brust)")]
    [InlineData("hähnchenschenkel", "Hähnchenschenkel (Unterschenkel)")]
    [InlineData("rindfleisch", "Rindfleisch (Brustkern)")]
    [InlineData("rindfleisch", "Rindfleisch (Hack)")]
    [InlineData("schweinefleisch", "Schweinefleisch (Rippchen)")]
    [InlineData("schweinebraten", "Schweinebraten (Schinkenbraten)")]
    [InlineData("rindersteak", "Rindersteak (Beef)")]
    [InlineData("rindersteak", "Rindersteak (Rinderfond)")]
    [InlineData("rumpsteak", "Rumpsteak (Black Angus Beef)")]
    [InlineData("rumpsteak oder lamm", "Rumpsteak oder Lamm")]
    [InlineData("lamm oder rumpsteak", "Lamm oder Rumpsteak")]
    [InlineData("lamm und rumpsteak", "Lamm, Rumpsteak")]
    [InlineData("rumpsteak und huhn", "Rumpsteak und Huhn")]
    [InlineData("rumpsteak oder hähnchenbrust", "Rumpsteak (oder Hähnchenbrust)")]
    [InlineData("entrecôte oder schweinefilet", "Entrecôte (oder Schweinefilet)")]
    [InlineData("entrecôte oder lamm", "Entrecôte, alternativ Lamm")]
    [InlineData("roastbeef und huhn", "Roastbeef, Lamm, Huhn")]
    [InlineData("rumpsteak", "Rumpsteak (Rind, kein Schwein)")]
    [InlineData("schweinefilet", "Schweinefilet (in Speck gewickelt)")]
    [InlineData("schweinefilet und speck", "Schweinefilet, Speck")]
    public void LineThatContradictsNothing_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("Rumpsteak, wilder Thymian")]
    [InlineData("Rumpsteak, 1 Strauß Petersilie")]
    public void HerbNextToTheCut_IsNoAnimal(string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("rumpsteak", raw));

    [Theory]
    [InlineData("beef bacon", "Beef Bacon")]
    [InlineData("ribeye bacon", "Ribeye Bacon")]
    [InlineData("ribeye-bacon", "Ribeye-Bacon")]
    [InlineData("tafelspitz bacon", "Tafelspitz Bacon")]
    public void Beef_DoesNotHideTheBaconBehindIt(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
}
