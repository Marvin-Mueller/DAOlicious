using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A powder or paste of several foods is rated by the strictest, not by the last one. Small fixture with made-up
/// classes, so the tests run without the full list (ADR 0016) and say nothing about it.
/// </summary>
public class PowderOfFoodsTests
{
    private const string SighiFixtureJson = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Paprika", "canonical_name": "paprika", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Basilikum", "canonical_name": "basilikum", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zwiebel", "canonical_name": "zwiebel", "category": "Other", "class": "Uncertain", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Zwiebelpulver", "canonical_name": "zwiebelpulver", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kirsche", "canonical_name": "kirsche", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kirsch", "canonical_name": "kirsch", "category": "Other", "class": "Avoid", "mechanisms": ["DaoInhibitor"], "freshness_dependent": false },
          { "name": "Milch", "canonical_name": "milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Milchpulver", "canonical_name": "milchpulver", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Buttermilch", "canonical_name": "buttermilch", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Butter", "canonical_name": "butter", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zitrone", "canonical_name": "zitrone", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Eier", "canonical_name": "eier", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Walnuss", "canonical_name": "walnuss", "category": "Other", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixtureJson, "[]"));

    private static HistamineProfile? Histamine(string name) => Kb.LookupProfile(name, name)?.Histamine;

    private static bool IsOpen(string name) => Kb.GapOf(name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    [Theory]
    [InlineData("tomaten-paprika-paste")]
    [InlineData("paprika-tomaten-paste")]
    [InlineData("tomaten-paprikapaste")]
    [InlineData("tomaten paprika paste")]
    [InlineData("tomaten/paprika-paste")]
    [InlineData("tomaten - paprika - paste")]
    [InlineData("milde tomaten-paprika-paste")]
    [InlineData("tomaten-paprika-paste ohne zucker")]
    [InlineData("paprika-tomaten-basilikum-paste")]
    [InlineData("tomaten-basilikum-pulver")]
    [InlineData("tomaten-basilikum-granulat")]
    [InlineData("tomaten-basilikum-würfel")]
    // Powders with an entry of their own hide the food in front no less.
    [InlineData("tomaten-milchpulver")]
    [InlineData("tomaten-zwiebelpulver")]
    public void StrictestFood_RatesThePowder(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Histamine(name)?.Class);
        Assert.False(IsOpen(name));
    }

    [Theory]
    [InlineData("paprika-basilikum-paste")]
    [InlineData("kirsch-paprika-pulver")]
    [InlineData("tomaten-freie paprika-paste")]
    [InlineData("glutenfreier paprika-basilikum-würfel")]
    [InlineData("bio-zwiebelpulver")]
    [InlineData("zitronen-gras-paprika-paste")]
    public void WithoutAStricterFood_StaysWellTolerated(string name) =>
        Assert.Equal(ToleranceClass.WellTolerated, Histamine(name)?.Class);

    [Fact]
    public void TwoWordsOfOneFood_AreThatFood() =>
        Assert.Equal(ToleranceClass.Avoid, Histamine("butter-milch-pulver")?.Class);

    [Fact]
    public void EveryFood_GivesItsMechanisms() =>
        Assert.Equal(
            HistamineMechanisms.HistamineLiberator | HistamineMechanisms.OtherBiogenicAmines,
            Histamine("tomaten-zwiebel-paste")?.Mechanisms);

    [Fact]
    public void UnratedLastFood_KeepsTheWarningButNoMilderRating()
    {
        Assert.Equal(ToleranceClass.Avoid, Histamine("tomaten-blubber-paste")?.Class);
        Assert.False(IsOpen("tomaten-blubber-paste"));
        Assert.True(IsOpen("paprika-blubber-paste"));
        Assert.True(IsOpen("zwiebel-blubber-paste"));
    }

    [Theory]
    [InlineData("walnuss-tomaten-paste")]
    [InlineData("tomaten-walnuss-paste")]
    public void SwapOfOneFood_DoesNotSettleTheHistamineOfTheOther(string name)
    {
        Assert.Contains(Kb.FindAll("walnuss", "walnuss", CookingContext.Any), s => s.Fixes is { Histamine: true });
        Assert.DoesNotContain(Kb.FindAll(name, name, CookingContext.Any), s => s.Fixes is null or { Histamine: true });
    }
}
