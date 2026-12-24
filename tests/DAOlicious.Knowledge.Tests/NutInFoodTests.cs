using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Histamine of a food with nuts in it (KnowledgeBase.Nuts.cs), on a small made-up list: the demo
/// excerpt rates neither a sausage nor a well tolerated nut, and CI has only that one.
/// </summary>
public sealed class NutInFoodTests
{
    private const string SighiJson = """
        [
          { "name": "Rohwurst", "canonical_name": "rohwurst", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Pistazien", "canonical_name": "pistazie", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mandeln", "canonical_name": "mandeln", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Cashewnuss", "canonical_name": "cashewnuss", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Walnuss", "canonical_name": "walnuss", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Nüsse (allgemein)", "canonical_name": "nüsse", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Brot", "canonical_name": "brot", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Poulet", "canonical_name": "poulet", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Kalb", "canonical_name": "kalb", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Zwieback", "canonical_name": "zwieback", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]"));

    [Theory]
    [InlineData("rohwurst mit pistazienkernen", ToleranceClass.Avoid)]
    [InlineData("rohwurst-pistazienkerne", ToleranceClass.Avoid)]
    [InlineData("rohwurst - pistazienkerne", ToleranceClass.Avoid)]
    [InlineData("rohwurst pistazienkerne", ToleranceClass.Avoid)]
    [InlineData("brot mit rohwurst pistazienkernen", ToleranceClass.Avoid)]
    [InlineData("rohwurst mit mandelkernen", ToleranceClass.Avoid)]
    [InlineData("brot mit mandelkernen", ToleranceClass.Uncertain)]
    [InlineData("brot mit pistazienkernen", ToleranceClass.WellTolerated)]
    [InlineData("brot mit nusskernen", ToleranceClass.Uncertain)]
    public void FoodInFront_TheWorstRatingCounts(string name, ToleranceClass expected) => AssertRated(name, expected);

    [Theory]
    [InlineData("brot ohne milch walnuss", ToleranceClass.Avoid)]
    [InlineData("brot ohne milch walnusskerne", ToleranceClass.Avoid)]
    [InlineData("brot ohne milch-walnuss", ToleranceClass.Avoid)]
    [InlineData("rohwurst ohne milch pistazie", ToleranceClass.Avoid)]
    [InlineData("blubber ohne milch walnuss", ToleranceClass.Avoid)]
    [InlineData("rohwurst ohne milch pistazienkerne", ToleranceClass.Avoid)]
    [InlineData("brot ohne rohwurst pistazienkerne", ToleranceClass.WellTolerated)]
    [InlineData("brot ohne gehackte walnusskerne", ToleranceClass.WellTolerated)]
    public void Without_LeavesOutOnlyTheNutsRightBehindIt(string name, ToleranceClass expected) => AssertRated(name, expected);

    [Theory]
    [InlineData("cashew-pistazienkerne")]
    [InlineData("mandel pistazienkerne")]
    public void TwoNuts_TheStricterOneCounts(string name) => AssertRated(name, ToleranceClass.Uncertain);

    [Theory]
    [InlineData("bio-pistazienkerne", ToleranceClass.WellTolerated)]
    [InlineData("gehackte pistazienkerne", ToleranceClass.WellTolerated)]
    [InlineData("tk-mandelkerne", ToleranceClass.Uncertain)]
    [InlineData("blubber-mandelkerne", ToleranceClass.Uncertain)]
    [InlineData("cashew-nusskerne", ToleranceClass.Uncertain)]
    public void DescribingWord_LeavesTheRatingOfTheNut(string name, ToleranceClass expected) => AssertRated(name, expected);

    [Theory]
    [InlineData("blubber-pistazienkerne")]
    [InlineData("blubber mit pistazienkernen")]
    [InlineData("walnusskern-blubber")]
    [InlineData("müsli ohne milch pistazie")]
    public void UnratedFood_KeepsTheGap(string name) => Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, name));

    [Theory]
    [InlineData("walnusskern-zwieback", ToleranceClass.Avoid)]
    [InlineData("walnussstücke zwieback", ToleranceClass.Avoid)]
    [InlineData("mandelkern-zwieback", ToleranceClass.Uncertain)]
    [InlineData("pistazienkern-zwieback", ToleranceClass.WellTolerated)]
    public void NutBeforeAFood_NeverHidesBehindIt(string name, ToleranceClass expected) => AssertRated(name, expected);

    [Theory]
    [InlineData("poulet mit mandelkernen", ToleranceClass.Uncertain, false)]
    [InlineData("poulet ohne haut mandel", ToleranceClass.Uncertain, false)]
    [InlineData("poulet mit pistazienkernen", ToleranceClass.Uncertain, true)]
    [InlineData("poulet ohne haut pistazie", ToleranceClass.Uncertain, true)]
    [InlineData("kalb mit mandelkernen", ToleranceClass.Uncertain, false)]
    public void FreshFood_NeitherExcusesTheNutNorLosesItsMechanism(string name, ToleranceClass expected, bool freshnessDependent)
    {
        AssertRated(name, expected);
        var histamine = Kb.LookupProfile(name, name)!.Histamine;
        Assert.Equal(freshnessDependent, histamine.FreshnessDependent);
        Assert.True(histamine.Mechanisms.HasFlag(HistamineMechanisms.HighHistamineContent));
        Assert.Equal(!freshnessDependent, histamine.Mechanisms.HasFlag(HistamineMechanisms.HistamineLiberator));
    }

    [Theory]
    [InlineData("kalb ohne knochen nuss")]
    [InlineData("kalb ohne knochen z.b. nuss")]
    public void NussBehindMeat_IsTheCut(string name)
    {
        AssertRated(name, ToleranceClass.WellTolerated);
        Assert.True(Kb.LookupProfile(name, name)!.Histamine.FreshnessDependent);
    }

    [Theory]
    [InlineData("kalb ohne knochen walnuss")]
    [InlineData("rohwurst ohne milch nuss")]
    public void ANamedNutOrASausage_StaysStrict(string name) => AssertRated(name, ToleranceClass.Avoid);

    [Theory]
    [InlineData("walnussstücke für zwieback", ToleranceClass.Avoid)]
    [InlineData("walnuss für brot", ToleranceClass.Avoid)]
    [InlineData("pistazienkerne für brot", ToleranceClass.WellTolerated)]
    [InlineData("pistazienkerne für tomaten-paprika-paste", ToleranceClass.WellTolerated)]
    [InlineData("rohwurst mit pistazienkernen für brot", ToleranceClass.Avoid)]
    public void NutBoughtForADish_IsRatedAsTheNut(string name, ToleranceClass expected) => AssertRated(name, expected);

    private static void AssertRated(string name, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(name, name)!.Histamine.Class);
        Assert.NotEqual(KnowledgeGap.Histamine, Kb.GapOf(name, name));
    }
}
